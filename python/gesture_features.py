"""
gesture_features.py - everything about turning hand landmarks into a gesture.

Pure numpy (no camera, no MediaPipe), so it can be tested anywhere.

The four game gestures:
    point  - index finger up   -> steer the ship (neutral)
    fist   - closed hand       -> fire the cannons
    open   - flat open palm    -> energy shield
    peace  - index + middle    -> NOVA bomb (when charged)
"""
from __future__ import annotations

import math
import os
from collections import Counter, deque

import numpy as np

GESTURES = ["point", "fist", "open", "peace"]
NUM_FEATURES = 63  # 21 landmarks x (x, y, z)
FEATURE_VERSION = 1

# MediaPipe landmark indices
WRIST, MIDDLE_MCP = 0, 9
FINGERS = {  # name: (pip index, tip index)
    "index": (6, 8),
    "middle": (10, 12),
    "ring": (14, 16),
    "pinky": (18, 20),
}


# --------------------------------------------------------------------------- features
def normalize_landmarks(landmarks, handedness: str = "Right") -> np.ndarray:
    """
    Make the landmarks independent of where the hand is, how big it looks,
    how it is rotated in the image, and which hand it is.

    1. Move the wrist to the origin.
    2. Mirror left hands so every hand looks like a right hand.
    3. Rotate so wrist -> middle-finger base points straight up.
    4. Divide by that distance (hand size), so near/far hands look the same.

    Returns a (21, 3) array.
    """
    p = np.asarray(landmarks, dtype=np.float32).reshape(21, 3).copy()
    p -= p[WRIST]
    if handedness == "Left":
        p[:, 0] *= -1.0

    vx, vy = float(p[MIDDLE_MCP, 0]), float(p[MIDDLE_MCP, 1])
    size = math.hypot(vx, vy)
    if size < 1e-6:
        return np.zeros((21, 3), dtype=np.float32)

    theta = -math.pi / 2.0 - math.atan2(vy, vx)  # rotate (vx, vy) onto "up" (0, -1)
    c, s = math.cos(theta), math.sin(theta)
    x = p[:, 0] * c - p[:, 1] * s
    y = p[:, 0] * s + p[:, 1] * c
    out = np.stack([x, y, p[:, 2]], axis=1) / size
    return out.astype(np.float32)


def landmark_features(landmarks, handedness: str = "Right") -> np.ndarray:
    """The 63-number feature vector the ML model is trained on."""
    return normalize_landmarks(landmarks, handedness).reshape(-1)


# --------------------------------------------------------------------------- rule-based fallback
def finger_states(landmarks, handedness: str = "Right") -> dict[str, bool]:
    """Which of the four fingers are extended? (thumb is ignored: it is unreliable)."""
    p = normalize_landmarks(landmarks, handedness)
    dist = np.linalg.norm(p[:, :2], axis=1)  # distance from the wrist, in hand-sizes
    return {
        name: bool(dist[tip] > dist[pip] * 1.05)
        for name, (pip, tip) in FINGERS.items()
    }


def rule_based_gesture(landmarks, handedness: str = "Right") -> str:
    """Simple hand-written classifier. Works out of the box, no training needed."""
    f = finger_states(landmarks, handedness)
    count = sum(f.values())
    if count >= 3:
        return "open"
    if f["index"] and f["middle"] and not f["ring"] and not f["pinky"]:
        return "peace"
    if count == 0:
        return "fist"
    return "point"  # index up (or anything ambiguous) = neutral steering


# --------------------------------------------------------------------------- classifier
class GestureClassifier:
    """Uses your trained model if it exists, otherwise the rule-based fallback."""

    def __init__(self, model_path: str | None = None, min_confidence: float = 0.55) -> None:
        self.model = None
        self.classes = list(GESTURES)
        self.min_confidence = min_confidence
        self.name = "rule-based"
        if model_path and os.path.exists(model_path):
            import joblib  # imported lazily so the rule-based mode needs nothing extra

            bundle = joblib.load(model_path)
            if bundle.get("feature_version") != FEATURE_VERSION:
                print("Warning: model was trained with different features - retrain it.")
            self.model = bundle["model"]
            self.classes = list(bundle["classes"])
            self.name = f"ML model ({bundle.get('model_name', 'sklearn')})"

    def predict(self, landmarks, handedness: str = "Right") -> tuple[str, float]:
        if self.model is None:
            return rule_based_gesture(landmarks, handedness), 1.0
        feats = landmark_features(landmarks, handedness)[None, :]
        proba = self.model.predict_proba(feats)[0]
        best = int(np.argmax(proba))
        if proba[best] < self.min_confidence:  # model unsure -> trust the rules
            return rule_based_gesture(landmarks, handedness), float(proba[best])
        return self.classes[best], float(proba[best])


# --------------------------------------------------------------------------- smoothing
class OneEuroFilter:
    """
    Jitter-killer for the hand position ("1 euro filter"): heavy smoothing when the
    hand is slow (no shake), light smoothing when it moves fast (no lag).
    """

    def __init__(self, min_cutoff: float = 1.5, beta: float = 6.0, d_cutoff: float = 1.0) -> None:
        self.min_cutoff, self.beta, self.d_cutoff = min_cutoff, beta, d_cutoff
        self._x = self._dx = self._t = None

    @staticmethod
    def _alpha(cutoff: float, dt: float) -> float:
        tau = 1.0 / (2.0 * math.pi * cutoff)
        return 1.0 / (1.0 + tau / dt)

    def reset(self) -> None:
        self._x = self._dx = self._t = None

    @property
    def value(self) -> float:
        """Last filtered value (0.5 = screen centre if nothing has been filtered yet)."""
        return 0.5 if self._x is None else float(self._x)

    def __call__(self, x: float, t: float) -> float:
        if self._t is None:
            self._x, self._dx, self._t = x, 0.0, t
            return x
        dt = max(t - self._t, 1e-6)
        dx = (x - self._x) / dt
        a_d = self._alpha(self.d_cutoff, dt)
        self._dx = a_d * dx + (1.0 - a_d) * self._dx
        cutoff = self.min_cutoff + self.beta * abs(self._dx)
        a = self._alpha(cutoff, dt)
        self._x = a * x + (1.0 - a) * self._x
        self._t = t
        return self._x


class GestureSmoother:
    """A gesture only changes after it wins a majority of the last few frames (no flicker)."""

    def __init__(self, window: int = 5, needed: int = 3, initial: str = "point") -> None:
        self.history: deque[str] = deque(maxlen=window)
        self.needed = needed
        self.current = initial

    def update(self, label: str) -> str:
        self.history.append(label)
        best, count = Counter(self.history).most_common(1)[0]
        if count >= self.needed:
            self.current = best
        return self.current

    def reset(self, initial: str = "point") -> None:
        self.history.clear()
        self.current = initial


# --------------------------------------------------------------------------- synthetic hands (for tests)
_BASES = {  # MCP joint positions of a right hand, in hand-size units (wrist at 0,0; y up = negative)
    "index": (-0.32, -0.95),
    "middle": (0.0, -1.0),
    "ring": (0.30, -0.93),
    "pinky": (0.58, -0.82),
}
_FINGER_IDX = {"index": 5, "middle": 9, "ring": 13, "pinky": 17}
_EXTENDED = {"point": {"index"}, "fist": set(), "open": {"index", "middle", "ring", "pinky"},
             "peace": {"index", "middle"}}


def synthetic_hand(gesture: str, rng: np.random.Generator, handedness: str = "Right") -> np.ndarray:
    """A fake but anatomically plausible (21, 3) hand, with noise/rotation/scale. For tests."""
    lm = np.zeros((21, 3), dtype=np.float32)
    ext = _EXTENDED[gesture]
    lengths = rng.uniform(0.9, 1.1)
    for name, base_idx in _FINGER_IDX.items():
        bx, by = _BASES[name]
        if name in ext:
            offs = [(0, 0), (0, -0.45), (0, -0.72), (0, -0.95)]
        else:
            offs = [(0, 0), (0, -0.40), (0, -0.25), (0, -0.05)]
        for j, (ox, oy) in enumerate(offs):
            lm[base_idx + j, 0] = bx + ox * lengths
            lm[base_idx + j, 1] = by + oy * lengths
    thumb_out = gesture in ("open", "point", "peace")
    thumb = [(-0.30, -0.25), (-0.55, -0.50), (-0.75, -0.70), (-0.90, -0.90)] if thumb_out else \
            [(-0.30, -0.25), (-0.45, -0.55), (-0.30, -0.75), (-0.15, -0.80)]
    for j, (tx, ty) in enumerate(thumb):
        lm[1 + j, 0], lm[1 + j, 1] = tx, ty

    lm[:, :2] += rng.normal(0, 0.03, size=(21, 2)).astype(np.float32)
    lm[:, 2] = rng.normal(0, 0.03, size=21).astype(np.float32)

    angle = rng.uniform(-0.6, 0.6)
    c, s = math.cos(angle), math.sin(angle)
    xr = lm[:, 0] * c - lm[:, 1] * s
    yr = lm[:, 0] * s + lm[:, 1] * c
    lm[:, 0], lm[:, 1] = xr, yr
    if handedness == "Left":
        lm[:, 0] *= -1
    lm[:, :2] = lm[:, :2] * rng.uniform(0.15, 0.4) + rng.uniform(0.3, 0.7, size=2)
    return lm
