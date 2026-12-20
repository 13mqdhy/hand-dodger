"""
gesture_sender.py - the bridge between your hand and the game.

Reads the webcam, finds your hand with MediaPipe, works out which gesture you are
making (ML model if you trained one, otherwise simple rules), smooths everything,
and streams it to Unity over UDP ~30 times per second.

Run:   python gesture_sender.py
Keys:  q = quit    r = switch between ML model and rule-based gestures

Message format (plain text, one line per UDP packet):
    x,y,gesture,confidence,tracked
    e.g.  0.4312,0.6120,fist,0.97,1
  x, y     hand position, 0..1  (x: left->right, y: bottom->top)
  gesture  point | fist | open | peace | none
  tracked  1 if a hand is visible, 0 if not
"""
from __future__ import annotations

import argparse
import os
import socket
import time

import cv2
import numpy as np

from gesture_features import GestureClassifier, GestureSmoother, OneEuroFilter
from hand_tracker import CYAN, MAGENTA, HandTracker, draw_hand, open_camera

HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_MODEL = os.path.join(HERE, "models", "gesture_model.joblib")

# Palm centre = average of wrist and the four finger-base joints: very stable.
PALM_POINTS = [0, 5, 9, 13, 17]


def remap(v: float, active: float) -> float:
    """Only the central `active` fraction of the camera image maps to the full game area,
    so you never have to reach the very edge of the frame."""
    lo = 0.5 - active / 2.0
    return float(np.clip((v - lo) / active, 0.0, 1.0))


def draw_hud(frame, text_lines, color=CYAN):
    y = 28
    for line in text_lines:
        cv2.putText(frame, line, (12, y), cv2.FONT_HERSHEY_SIMPLEX, 0.65, (0, 0, 0), 4, cv2.LINE_AA)
        cv2.putText(frame, line, (12, y), cv2.FONT_HERSHEY_SIMPLEX, 0.65, color, 2, cv2.LINE_AA)
        y += 26


def main() -> None:
    ap = argparse.ArgumentParser(description="Stream hand position + gesture to the Unity game.")
    ap.add_argument("--camera", type=int, default=0, help="webcam index (try 1 if 0 is wrong)")
    ap.add_argument("--host", default="127.0.0.1")
    ap.add_argument("--port", type=int, default=5055)
    ap.add_argument("--model", default=DEFAULT_MODEL, help="trained gesture model (optional)")
    ap.add_argument("--rules", action="store_true", help="ignore the ML model, use rules only")
    ap.add_argument("--range-x", type=float, default=0.70, help="share of image width used for steering")
    ap.add_argument("--range-y", type=float, default=0.60, help="share of image height used for steering")
    ap.add_argument("--no-preview", action="store_true", help="do not open the preview window")
    args = ap.parse_args()

    classifier = GestureClassifier(None if args.rules else args.model)
    rules_classifier = GestureClassifier(None)
    use_model = classifier.model is not None
    print(f"Gesture classifier : {classifier.name}")
    print(f"Sending to Unity   : udp://{args.host}:{args.port}")
    if not use_model:
        print("Tip: collect_data.py + train_model.py let you train your own gesture model.")

    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    target = (args.host, args.port)

    cap = open_camera(args.camera)
    if not cap.isOpened():
        raise SystemExit("Could not open the webcam. Close other apps using it, or try --camera 1.")

    fx, fy = OneEuroFilter(), OneEuroFilter()
    smoother = GestureSmoother()
    fps, last_t = 0.0, time.perf_counter()
    last_label, last_conf = "none", 0.0
    lost_frames = 0

    with HandTracker() as tracker:
        while True:
            ok, frame = cap.read()
            if not ok:
                print("Lost the webcam feed.")
                break
            frame = cv2.flip(frame, 1)  # mirror: moving your hand right moves it right on screen
            now = time.perf_counter()
            hand = tracker.detect(frame, now * 1000.0)

            if hand is not None:
                lost_frames = 0
                palm = hand.landmarks[PALM_POINTS, :2].mean(axis=0)
                x = fx(remap(float(palm[0]), args.range_x), now)
                y = fy(remap(1.0 - float(palm[1]), args.range_y), now)  # flip: up = bigger y

                active = classifier if use_model else rules_classifier
                raw, conf = active.predict(hand.landmarks, hand.handedness)
                label = smoother.update(raw)
                last_label, last_conf = label, conf
                msg = f"{x:.4f},{y:.4f},{label},{conf:.2f},1"
                if not args.no_preview:
                    draw_hand(frame, hand.landmarks)
            else:
                lost_frames += 1
                if lost_frames > 3:  # ignore 1-2 dropped frames
                    fx.reset(), fy.reset(), smoother.reset()
                    last_label, last_conf = "none", 0.0
                    msg = "0.5000,0.5000,none,0.00,0"
                else:
                    msg = f"{fx.value:.4f},{fy.value:.4f},{last_label},{last_conf:.2f},1"

            sock.sendto(msg.encode("ascii"), target)

            fps = 0.9 * fps + 0.1 / max(now - last_t, 1e-6)
            last_t = now

            if not args.no_preview:
                color = CYAN if last_label != "none" else MAGENTA
                draw_hud(
                    frame,
                    [
                        f"gesture: {last_label.upper()}  ({last_conf:.0%})",
                        f"{fps:4.0f} fps   {classifier.name if use_model else 'rule-based'}",
                    ],
                    color,
                )
                h = frame.shape[0]
                cv2.putText(frame, "q quit   r toggle ML/rules", (12, h - 12),
                            cv2.FONT_HERSHEY_SIMPLEX, 0.5, (220, 220, 220), 1, cv2.LINE_AA)
                cv2.imshow("Hand Dodger - hand tracker", frame)
                key = cv2.waitKey(1) & 0xFF
                if key == ord("q"):
                    break
                if key == ord("r") and classifier.model is not None:
                    use_model = not use_model
                    print("Using", classifier.name if use_model else "rule-based")
            else:
                time.sleep(0.001)

    sock.sendto(b"0.5000,0.5000,none,0.00,0", target)
    cap.release()
    cv2.destroyAllWindows()


if __name__ == "__main__":
    main()
