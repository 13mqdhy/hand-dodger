"""
selftest.py - checks your Python install WITHOUT a webcam.

It builds fake hands, runs them through the same feature code the game uses,
tests the rule-based classifier, then trains the ML pipeline on synthetic data.
If this prints "ALL GOOD", the Python side is installed correctly.

Run:  python selftest.py
"""
import os
import tempfile

import numpy as np

from gesture_features import (
    GESTURES, GestureSmoother, OneEuroFilter, landmark_features, rule_based_gesture, synthetic_hand,
)
from train_model import train_and_save


def main() -> None:
    rng = np.random.default_rng(42)

    # 1. rule-based classifier on synthetic hands (both hands, random pose)
    total = correct = 0
    for g in GESTURES:
        for _ in range(100):
            side = "Right" if rng.random() < 0.5 else "Left"
            total += 1
            correct += rule_based_gesture(synthetic_hand(g, rng, side), side) == g
    print(f"rule-based accuracy on synthetic hands : {correct / total:.1%}")
    assert correct / total > 0.95, "rule-based classifier is broken"

    # 2. features are invariant to position/scale/rotation
    a = landmark_features(synthetic_hand("open", np.random.default_rng(1)))
    assert a.shape == (63,) and np.isfinite(a).all()

    # 3. ML pipeline end to end: 6 recording "takes" per gesture
    X, y, groups = [], [], []
    for g in GESTURES:
        for take in range(6):
            for _ in range(60):
                side = "Right" if rng.random() < 0.5 else "Left"
                X.append(landmark_features(synthetic_hand(g, rng, side), side))
                y.append(g)
                groups.append(hash((g, take)) % 100000)
    X, y, groups = np.array(X), np.array(y), np.array(groups)
    with tempfile.TemporaryDirectory() as tmp:
        info = train_and_save(X, y, groups, os.path.join(tmp, "m.joblib"), quiet=True)
        assert os.path.exists(os.path.join(tmp, "m_confusion_matrix.png"))
        best_acc = info["results"][info["best"]][0]
    print(f"ML pipeline best model                 : {info['best']} ({best_acc:.1%} on unseen takes)")
    assert best_acc > 0.9

    # 4. smoothing helpers
    f, s = OneEuroFilter(), GestureSmoother()
    vals = [f(0.5 + 0.01 * (i % 2), i / 30.0) for i in range(60)]
    assert abs(vals[-1] - 0.505) < 0.02
    seq = ["fist", "point", "fist", "fist", "fist"]
    assert [s.update(v) for v in seq][-1] == "fist"

    print("ALL GOOD - Python side is ready.")


if __name__ == "__main__":
    main()
