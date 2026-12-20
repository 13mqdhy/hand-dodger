"""
hand_tracking.py - the simplest possible demo: webcam + hand skeleton.

Use this first to check that your camera and MediaPipe work.
(Updated for the current MediaPipe - the old `mp.solutions.hands` API is gone.)

Run:  python hand_tracking.py      (press q to quit)
"""
import time

import cv2

from hand_tracker import HandTracker, draw_hand, open_camera


def main() -> None:
    cap = open_camera(0)
    if not cap.isOpened():
        raise SystemExit("Could not open the webcam.")
    with HandTracker() as tracker:
        while True:
            ok, frame = cap.read()
            if not ok:
                break
            frame = cv2.flip(frame, 1)  # mirror so left/right feels natural
            hand = tracker.detect(frame, time.perf_counter() * 1000.0)
            if hand is not None:
                draw_hand(frame, hand.landmarks)
                palm = hand.landmarks[9]  # base of the middle finger
                text = f"x={palm[0]:.2f}  y={palm[1]:.2f}  ({hand.handedness})"
                cv2.putText(frame, text, (10, 30), cv2.FONT_HERSHEY_SIMPLEX, 0.8, (0, 255, 0), 2)
            cv2.imshow("Hand Tracking - press q to quit", frame)
            if cv2.waitKey(1) & 0xFF == ord("q"):
                break
    cap.release()
    cv2.destroyAllWindows()


if __name__ == "__main__":
    main()
