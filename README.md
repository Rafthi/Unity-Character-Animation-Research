# Character locomotion and procedural animation in Unity

**Technical art research · Unity 6.3 LTS · C# · Work in progress**

What should a character do when the player reverses direction twice before the first turn finishes? I use this case to study how quickly movement can respond while keeping the timing and foot contact of an authored animation.

I adapted a tutorial-based hierarchical finite state machine (HFSM), built diagnostics for turns and retargeting, and prototyped independent foot placement. This repository contains **selected source files for review** from two stages of that work. The examples depend on the original project.

**Start with** [turn detection](Source/Movement/RunTurnProbe.cs) · [foot planting](Source/FootIK/GroundedState.cs) · [rig comparison](Source/Editor/HumanoidRigProbe.cs)

## 01 · Locomotion and direction changes

In the current controller, movement states drive predefined Animator transitions. I tested a rapid forward → back → forward input sequence and found that a second change can arrive while the previous turn is still playing. To investigate when a turn should start, I separated the decision to request a turn from animation playback.

![Blue path shows current state transitions. Orange path shows proposed hybrid animation selection.](Figures/HFSM-White.png)

The orange path is a proposal. **Trajectory prediction already runs as a diagnostic.** Motion matching has yet to select poses in this controller.

| Source | What to look for |
| --- | --- |
| [MovementTrajectoryPreview](Source/Movement/MovementTrajectoryPreview.cs) | Five samples at 0.2-second intervals show where continued input or braking could take the character on flat ground. |
| [RunTurnProbe](Source/Movement/RunTurnProbe.cs) | Compares camera-relative input with predicted motion, waits for a stable direction and records a turn request in 45° increments. It does not play a clip. |
| [SeamSupport](Source/Movement/SeamSupport.cs) | Checks both sides of a narrow gap before accepting ground support. The fallback assumes nearly level surfaces and can still miss irregular edges. |

## 02 · Foot contact on slopes

In an earlier prototype, I used ground raycasts to position IK targets and align the feet with a slope. A foot should hold its contact point while the other swings forward.

![Schematic side view of a foot above a slope and the corrected sole on the same slope](Figures/Foot-IK-White.png)

[GroundedState](Source/FootIK/GroundedState.cs) uses separate thresholds for planting (0.65) and releasing (0.30). Between them, the previous contact state normally persists. Ground loss and step-up checks can override that decision. [FootIKContext](Source/FootIK/FootIKContext.cs) stores each locked target’s world position and rotation independently.

This prototype is separate from the current movement experiment. Both figures are explanatory diagrams.

## 03 · Diagnosing animation problems

- [HumanoidRigProbe](Source/Editor/HumanoidRigProbe.cs) compares the same clip across two Humanoid avatars at 61 sample points with Foot IK disabled. Normalized hip travel helps distinguish differences in motion from differences in leg length.
- [FootCurveMonitor](Source/Editor/FootCurveMonitor.cs) checks the left and right foot curves and Animator parameters. Its optional repair button adds missing float parameters to the shared base controller.

## Next experiment

Replay the same reversal sequence with the existing transitions and a hybrid controller. Keep the avatar, input timing and ground fixed. Compare time to reverse travel direction and horizontal foot drift during planted frames. These are planned measurements. No performance advantage has been established.

[Implementation notes and dependencies](NOTES.md) · [Tutorials and research references](REFERENCES.md)
