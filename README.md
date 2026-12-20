# HAND DODGER

A 3D space-survival game you fly with your bare hand. Your webcam tracks your hand, a small
machine-learning model recognises your gestures, and a Unity game turns them into controls.

```
 webcam --> Python (OpenCV + MediaPipe + your trained model) --UDP--> Unity 3D game
```

| Gesture | Action |
|---|---|
| Point (index finger up) | Steer the ship: move your hand anywhere in view |
| Fist | Fire the twin cannons |
| Open palm | Energy shield (drains while held, recharges when released) |
| Peace sign | NOVA bomb, destroys everything on screen once the bar is full |

Fly into gold energy cores for points, shield and nova charge. Big rocks split when shot.
Chain kills for a combo up to x5. "INCOMING WALL" warnings mean a wall of rocks with one gap.

Keyboard works too (no camera needed): WASD or arrows move, Space fire, Shift shield, E nova,
P pause, M mute. Hold an open palm (or press Space) to launch and to retry.

---

## 1. Python side (hand tracking) - 10 minutes

Python 3.10 to 3.12 is the safest choice for MediaPipe.

```
cd python
python -m venv venv
venv\Scripts\activate            (Mac/Linux: source venv/bin/activate)
pip install -r requirements.txt
python selftest.py               (should end with: ALL GOOD)
python hand_tracking.py          (see your hand skeleton; q quits)
```

The first run downloads an 8 MB hand model automatically. If your network blocks it, download
`hand_landmarker.task` from the URL printed in the error and save it in `python/models/`.

## 2. Unity side (the game) - 15 minutes

1. Install Unity Hub and a recent Unity (Unity 6 or 2022.3 LTS).
2. Create a new project from the **Universal 3D** template. (URP is required for the glow.)
3. Close Unity, copy this repo's `unity/Assets` folder over the new project's `Assets` folder, reopen.
4. Menu **Hand Dodger > Setup Project (run this first)**. It enables HDR, creates the scene and
   fixes the settings.
5. Press **Play**. The game runs with the keyboard straight away.

## 3. Play with your hand

1. Start the game in Unity (Play).
2. In a terminal: `python gesture_sender.py`. A camera window opens.
3. The bottom of the game screen should say **HAND LINKED**. Hold an open palm to launch.

Tips: good front light helps a lot. Keep your hand about 40 to 70 cm from the camera. If the wrong
camera opens, use `python gesture_sender.py --camera 1`.

## 4. Train your own gesture model (the ML part)

Without a model the game uses simple hand-written rules. To get the ML version:

```
python collect_data.py     (keys 1-4 record point/fist/open/peace, q saves)
python train_model.py
python gesture_sender.py   (it now says "ML model" and uses yours)
```

Record each gesture in 3 to 5 separate takes of 10 to 20 seconds. Change distance, height, tilt,
lighting and which hand between takes. Variety beats quantity.
`train_model.py` compares RandomForest, a neural network (MLP) and logistic regression with
**group k-fold cross-validation** (every test fold is made of recording takes the model never saw),
then saves the best one with a confusion-matrix image and a report in `python/models/`.

## How it works (interview cheat sheet)

* **Landmarks to features** (`gesture_features.py`): 21 hand landmarks become 63 numbers. They are
  made position-, scale-, rotation- and handedness-invariant: wrist to origin, mirror left hands,
  rotate so wrist-to-middle-knuckle points up, divide by hand size.
* **Honest evaluation**: neighbouring video frames are almost identical, so a random split leaks
  and reports about 100%. Splitting by recording take avoids that.
* **Rules fallback**: if the model is unsure (confidence below 0.55) the finger-extension rules decide.
* **Smoothing**: a One-Euro filter on hand position (steady when slow, responsive when fast) and a
  majority vote over 5 frames on the gesture, so nothing flickers.
* **Transport**: one small text packet per frame over UDP on localhost port 5055:
  `x,y,gesture,confidence,tracked`. Unity reads it on a background thread.
* **Game**: all 3D models, sounds, music, UI and effects are generated in code (no imported assets).
  Collisions are swept-sphere tests so fast bolts cannot tunnel through rocks at low frame rates.
  Start reading at `unity/Assets/Scripts/GameBootstrap.cs` and `GameManager.cs`.

## Troubleshooting

| Problem | Fix |
|---|---|
| Everything is dark or magenta in Unity | The project is not URP. Recreate it from the Universal 3D template. |
| No glow | Run the Setup menu again (it enables HDR). |
| Game says KEYBOARD MODE | Start `gesture_sender.py` after pressing Play, check no firewall blocks localhost UDP port 5055. |
| NO HAND IN VIEW | Better lighting, move your hand into the camera frame. |
| Wrong gestures | Train your own model (step 4) with varied takes. |
| Camera does not open | Close apps using the webcam, try `--camera 1`. |
| `mediapipe` will not install | Use Python 3.10 to 3.12. |
| Audio is silent at first | Music takes about a second to generate on launch. |

Ideas to extend it: boss fights, power-ups, a 2-hand mode, voice commands, leaderboards.
