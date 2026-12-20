"""
train_model.py - train and compare gesture classifiers on the data you collected.

What it does (good talking points for an interview):
  1. Loads data/gestures.csv  (63 normalised landmark features per sample).
  2. Compares three model families with GROUP cross-validation: every fold tests on
     recording takes the model never saw. A plain random split would leak almost
     identical neighbouring frames into the test set and report fake ~100% scores.
  3. Picks the best model by macro-F1, refits it on all data, saves it.
  4. Writes a confusion-matrix image and a markdown report next to the model.

Run:  python train_model.py
"""
from __future__ import annotations

import argparse
import csv
import datetime as dt
import os

import joblib
import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np
from sklearn.ensemble import RandomForestClassifier
from sklearn.metrics import accuracy_score, confusion_matrix, f1_score
from sklearn.model_selection import GroupKFold, StratifiedKFold, cross_val_predict
from sklearn.linear_model import LogisticRegression
from sklearn.neural_network import MLPClassifier
from sklearn.pipeline import make_pipeline
from sklearn.preprocessing import StandardScaler

from gesture_features import FEATURE_VERSION, GESTURES

HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_DATA = os.path.join(HERE, "data", "gestures.csv")
DEFAULT_OUT = os.path.join(HERE, "models", "gesture_model.joblib")


def load_dataset(path: str):
    labels, groups, rows = [], [], []
    with open(path, newline="") as f:
        reader = csv.reader(f)
        next(reader)  # header
        for row in reader:
            labels.append(row[0])
            groups.append(int(row[1]))
            rows.append([float(v) for v in row[2:]])
    return np.asarray(rows, dtype=np.float32), np.asarray(labels), np.asarray(groups)


def candidate_models() -> dict:
    return {
        "RandomForest": RandomForestClassifier(n_estimators=300, random_state=0, n_jobs=-1),
        "MLP (neural net)": make_pipeline(
            StandardScaler(),
            MLPClassifier(hidden_layer_sizes=(64, 32), max_iter=800, random_state=0),
        ),
        "Logistic regression": make_pipeline(StandardScaler(), LogisticRegression(max_iter=2000)),
    }


def make_splitter(y: np.ndarray, groups: np.ndarray):
    n_groups = len(np.unique(groups))
    if n_groups >= 4:
        return GroupKFold(n_splits=min(5, n_groups)), True
    print("WARNING: fewer than 4 separate recording takes, so the accuracy below is optimistic.")
    print("         Record each gesture in several separate takes for an honest score.\n")
    return StratifiedKFold(n_splits=5, shuffle=True, random_state=0), False


def train_and_save(X, y, groups, out_path: str = DEFAULT_OUT, quiet: bool = False) -> dict:
    classes = [g for g in GESTURES if g in set(y)]
    if len(classes) < 2:
        raise SystemExit("Need at least 2 different gestures in the data.")
    counts = {c: int((y == c).sum()) for c in classes}
    if not quiet:
        print("Samples per gesture:", counts)
    if min(counts.values()) < 30:
        raise SystemExit("Need at least 30 samples per gesture - record more with collect_data.py.")

    splitter, grouped = make_splitter(y, groups)
    splits = list(splitter.split(X, y, groups if grouped else None))

    results = {}
    for name, model in candidate_models().items():
        pred = cross_val_predict(model, X, y, cv=splits)
        results[name] = {
            "accuracy": accuracy_score(y, pred),
            "f1": f1_score(y, pred, average="macro"),
            "pred": pred,
        }

    best = max(results, key=lambda k: results[k]["f1"])
    if not quiet:
        print(f"\n{'model':<20}{'accuracy':>10}{'macro-F1':>10}")
        for name, r in results.items():
            star = "  <- best" if name == best else ""
            print(f"{name:<20}{r['accuracy']:>10.3f}{r['f1']:>10.3f}{star}")

    final = candidate_models()[best]
    final.fit(X, y)
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    joblib.dump(
        {
            "model": final,
            "classes": list(final.classes_),
            "feature_version": FEATURE_VERSION,
            "model_name": best,
            "cv_accuracy": results[best]["accuracy"],
            "trained_at": dt.datetime.now().isoformat(timespec="seconds"),
        },
        out_path,
    )

    # ---- confusion matrix picture + markdown report
    cm = confusion_matrix(y, results[best]["pred"], labels=classes)
    fig, ax = plt.subplots(figsize=(5, 4.2))
    ax.imshow(cm, cmap="Blues")
    ax.set_xticks(range(len(classes)), classes)
    ax.set_yticks(range(len(classes)), classes)
    ax.set_xlabel("predicted")
    ax.set_ylabel("actual")
    ax.set_title(f"{best}\ncross-validated accuracy {results[best]['accuracy']:.1%}")
    for i in range(len(classes)):
        for j in range(len(classes)):
            ax.text(j, i, cm[i, j], ha="center", va="center",
                    color="white" if cm[i, j] > cm.max() / 2 else "black")
    fig.tight_layout()
    base = os.path.splitext(out_path)[0]
    fig.savefig(base + "_confusion_matrix.png", dpi=150)
    plt.close(fig)

    with open(base + "_report.md", "w") as f:
        f.write("# Gesture model report\n\n")
        f.write(f"- trained: {dt.datetime.now():%Y-%m-%d %H:%M}\n")
        f.write(f"- samples: {len(y)} ({counts})\n")
        f.write(f"- validation: {'group k-fold (unseen takes)' if grouped else 'stratified k-fold (optimistic)'}\n")
        f.write(f"- chosen model: **{best}**\n\n| model | accuracy | macro-F1 |\n|---|---|---|\n")
        for name, r in results.items():
            f.write(f"| {name} | {r['accuracy']:.3f} | {r['f1']:.3f} |\n")
    if not quiet:
        print(f"\nSaved model  -> {out_path}")
        print(f"Saved report -> {base}_report.md and {base}_confusion_matrix.png")
    return {"best": best, "results": {k: (v['accuracy'], v['f1']) for k, v in results.items()}}


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--data", default=DEFAULT_DATA)
    ap.add_argument("--out", default=DEFAULT_OUT)
    args = ap.parse_args()
    if not os.path.exists(args.data):
        raise SystemExit(f"No data found at {args.data}\nRun collect_data.py first.")
    X, y, groups = load_dataset(args.data)
    train_and_save(X, y, groups, args.out)
    print("\nDone. Start the game bridge with:  python gesture_sender.py")


if __name__ == "__main__":
    main()
