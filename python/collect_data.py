"""
collect_data.py - record your own gesture samples to train the ML model.

Keys (click the camera window first):
    1 = point    2 = fist    3 = open palm    4 = peace
    Press a number to START recording that gesture, press it again (or SPACE) to STOP.
    q = save and quit

How to get a model that works well (this is the part that matters!):
  * Record each gesture in 3-5 SEPARATE short takes (10-20 seconds each).
  * Between takes change something: distance from the camera, hand height, tilt,
    lighting, left hand / right hand. Variety beats quantity.
  * Aim for 400+ samples per gesture.

Data is appended to data/gestures.csv. Every take gets its own `session` id so that
train_model.py can test on takes the model has never seen (honest accuracy).
"""
from __future__ import annotations

import csv
import os
import time

import cv2

from gesture_features import GESTURES, NUM_FEATURES, landmark_features
from hand_tracker import CYAN, MAGENTA, HandTracker, draw_hand, open_camera

HERE = os.path.dirname(os.path.abspath(__file__))
DATA_PATH = os.path.join(HERE, "data", "gestures.csv")
KEYS = {ord("1"): "point", ord("2"): "fist", ord("3"): "open", ord("4"): "peace"}
SAMPLES_PER_SECOND = 12
TARGET_PER_CLASS = 400


def load_counts() -> dict:
    counts = {g: 0 for g in GESTURES}
    if os.path.exists(DATA_PATH):
        with open(DATA_PATH, newline="") as f:
            reader = csv.reader(f)
            next(reader, None)
            for row in reader:
                if row and row[0] in counts:
                    counts[row[0]] += 1
    return counts


def put(frame, text, y, color=CYAN, scale=0.6):
    cv2.putText(frame, text, (12, y), cv2.FONT_HERSHEY_SIMPLEX, scale, (0, 0, 0), 4, cv2.LINE_AA)
    cv2.putText(frame, text, (12, y), cv2.FONT_HERSHEY_SIMPLEX, scale, color, 2, cv2.LINE_AA)


def main() -> None:
    os.makedirs(os.path.dirname(DATA_PATH), exist_ok=True)
    new_file = not os.path.exists(DATA_PATH)
    counts = load_counts()
    print("Existing samples:", counts)

    cap = open_camera(0)
    if not cap.isOpened():
        raise SystemExit("Could not open the webcam.")

    out = open(DATA_PATH, "a", newline="")
    writer = csv.writer(out)
    if new_file:
        writer.writerow(["label", "session"] + [f"f{i}" for i in range(NUM_FEATURES)])

    recording = None   # label currently being recorded
    session = 0
    last_sample = 0.0

    with HandTracker() as tracker:
        while True:
            ok, frame = cap.read()
            if not ok:
                break
            frame = cv2.flip(frame, 1)
            now = time.perf_counter()
            hand = tracker.detect(frame, now * 1000.0)

            if hand is not None:
                draw_hand(frame, hand.landmarks)
                if recording and now - last_sample >= 1.0 / SAMPLES_PER_SECOND:
                    feats = landmark_features(hand.landmarks, hand.handedness)
                    writer.writerow([recording, session] + [f"{v:.5f}" for v in feats])
                    counts[recording] += 1
                    last_sample = now

            # ---- on-screen help
            if recording:
                cv2.circle(frame, (frame.shape[1] - 30, 30), 12, (0, 0, 255), -1)
                put(frame, f"RECORDING: {recording.upper()}", 28, MAGENTA, 0.8)
            else:
                put(frame, "Press 1-4 to start recording", 28, CYAN, 0.7)
            if hand is None:
                put(frame, "no hand detected", 56, MAGENTA)

            y = 90
            for i, g in enumerate(GESTURES, start=1):
                bar = min(counts[g] / TARGET_PER_CLASS, 1.0)
                put(frame, f"{i} {g:<6} {counts[g]:4d}", y, CYAN if counts[g] >= TARGET_PER_CLASS else (255, 255, 255))
                cv2.rectangle(frame, (210, y - 14), (210 + int(150 * bar), y - 2), CYAN, -1)
                cv2.rectangle(frame, (210, y - 14), (360, y - 2), (200, 200, 200), 1)
                y += 28
            put(frame, "SPACE stop   q save+quit", frame.shape[0] - 12, (220, 220, 220), 0.5)

            cv2.imshow("Hand Dodger - collect gesture data", frame)
            key = cv2.waitKey(1) & 0xFF
            if key == ord("q"):
                break
            if key == ord(" "):
                recording = None
                out.flush()
            elif key in KEYS:
                label = KEYS[key]
                if recording == label:
                    recording = None
                    out.flush()
                else:
                    recording = label
                    session = int(time.time())  # new take = new session id
                    last_sample = 0.0

    out.close()
    cap.release()
    cv2.destroyAllWindows()
    print("Saved. Samples per gesture:", counts)
    print("Next: python train_model.py")


if __name__ == "__main__":
    main()
