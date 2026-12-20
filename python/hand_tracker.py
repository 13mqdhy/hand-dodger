"""
hand_tracker.py - a thin wrapper around MediaPipe's HandLandmarker (Tasks API).

Newer MediaPipe releases removed the old `mp.solutions.hands` API, so this project
uses the current "Tasks" API, which needs a small model file (hand_landmarker.task,
about 8 MB). It is downloaded automatically the first time you run anything.
"""
from __future__ import annotations

import os
import urllib.request
from dataclasses import dataclass

import cv2
import mediapipe as mp
import numpy as np
from mediapipe.tasks.python import BaseOptions, vision

MODEL_URL = (
    "https://storage.googleapis.com/mediapipe-models/hand_landmarker/"
    "hand_landmarker/float16/latest/hand_landmarker.task"
)
MODEL_PATH = os.path.join(
    os.path.dirname(os.path.abspath(__file__)), "models", "hand_landmarker.task"
)

# Colours are BGR because OpenCV uses BGR. They match the game's palette.
CYAN = (255, 225, 34)      # #22E1FF
MAGENTA = (154, 61, 255)   # #FF3D9A
GOLD = (74, 216, 255)      # #FFD84A


def ensure_model(path: str = MODEL_PATH) -> str:
    """Make sure the hand model file exists, downloading it on first use."""
    if os.path.exists(path) and os.path.getsize(path) > 1_000_000:
        return path
    os.makedirs(os.path.dirname(path), exist_ok=True)
    print("Downloading the hand-tracking model (about 8 MB, first run only)...")
    try:
        urllib.request.urlretrieve(MODEL_URL, path)
    except Exception as exc:  # network problems, proxies, etc.
        if os.path.exists(path):
            os.remove(path)
        raise SystemExit(
            f"\nCould not download the model automatically ({exc}).\n"
            f"Please download this file in your browser:\n  {MODEL_URL}\n"
            f"and save it as:\n  {path}\n"
        )
    return path


@dataclass
class Hand:
    landmarks: np.ndarray  # (21, 3): x, y in 0..1 image coordinates, z relative depth
    handedness: str        # "Left" or "Right"
    score: float           # detection confidence


class HandTracker:
    """Finds one hand per frame and returns its 21 landmarks."""

    def __init__(
        self,
        model_path: str | None = None,
        num_hands: int = 1,
        detect_conf: float = 0.6,
        presence_conf: float = 0.6,
        track_conf: float = 0.5,
    ) -> None:
        path = ensure_model(model_path or MODEL_PATH)
        options = vision.HandLandmarkerOptions(
            base_options=BaseOptions(model_asset_path=path),
            running_mode=vision.RunningMode.VIDEO,
            num_hands=num_hands,
            min_hand_detection_confidence=detect_conf,
            min_hand_presence_confidence=presence_conf,
            min_tracking_confidence=track_conf,
        )
        self._landmarker = vision.HandLandmarker.create_from_options(options)
        self._last_ts = -1

    def detect(self, frame_bgr: np.ndarray, timestamp_ms: float) -> Hand | None:
        # MediaPipe needs strictly increasing timestamps in VIDEO mode.
        ts = int(timestamp_ms)
        if ts <= self._last_ts:
            ts = self._last_ts + 1
        self._last_ts = ts

        rgb = cv2.cvtColor(frame_bgr, cv2.COLOR_BGR2RGB)
        image = mp.Image(image_format=mp.ImageFormat.SRGB, data=np.ascontiguousarray(rgb))
        result = self._landmarker.detect_for_video(image, ts)
        if not result.hand_landmarks:
            return None

        pts = np.array([[p.x, p.y, p.z] for p in result.hand_landmarks[0]], dtype=np.float32)
        category = result.handedness[0][0]
        return Hand(pts, category.category_name, float(category.score))

    def close(self) -> None:
        self._landmarker.close()

    def __enter__(self) -> "HandTracker":
        return self

    def __exit__(self, *exc) -> None:
        self.close()


def draw_hand(frame: np.ndarray, landmarks: np.ndarray) -> None:
    """Draw the hand skeleton onto a BGR frame (in place)."""
    h, w = frame.shape[:2]
    pts = [(int(x * w), int(y * h)) for x, y, _ in landmarks]
    for conn in vision.HandLandmarksConnections.HAND_CONNECTIONS:
        cv2.line(frame, pts[conn.start], pts[conn.end], CYAN, 2, cv2.LINE_AA)
    for p in pts:
        cv2.circle(frame, p, 4, MAGENTA, -1, cv2.LINE_AA)


def open_camera(index: int = 0, width: int = 640, height: int = 480) -> cv2.VideoCapture:
    """
    Open the webcam. On Windows we use the Media Foundation backend (OpenCV's default), which works
    with most laptop cameras. If your camera only works with the older DirectShow method, run
        set HD_CAMERA_BACKEND=dshow
    in the command window before starting the program.
    """
    backend = os.environ.get("HD_CAMERA_BACKEND", "").lower()
    if os.name == "nt" and backend == "dshow":
        cap = cv2.VideoCapture(index, cv2.CAP_DSHOW)
    elif os.name == "nt" and backend in ("", "msmf"):
        cap = cv2.VideoCapture(index, cv2.CAP_MSMF)
    else:
        cap = cv2.VideoCapture(index)
    cap.set(cv2.CAP_PROP_FRAME_WIDTH, width)
    cap.set(cv2.CAP_PROP_FRAME_HEIGHT, height)
    cap.set(cv2.CAP_PROP_BUFFERSIZE, 1)
    return cap
