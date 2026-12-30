# Character locomotion and procedural animation in Unity

**Technical art research · Unity 6.3 LTS · C# · Work in progress**

What should a character do when the player reverses direction twice before the first turn finishes? I use this case to study how quickly movement can respond while keeping the timing and foot contact of an authored animation.

I coded along with the [IndieWafflus movement tutorial](https://www.youtube.com/watch?v=kluTqsSUyN0) to build the initial hierarchical finite state machine (HFSM). I then revised the controller over successive experiments, built diagnostics for turns and retargeting, and prototyped independent foot placement. This repository contains **selected source files for review** from two stages of that work. The examples depend on the original project.

**Start with** [PlayerMovementStateMachine](Source/Modules/Movement_HFSM/Runtime/Characters/Player/StateMachines/Movement/PlayerMovementStateMachine.cs) · [turn detection](Source/Modules/TrajectoryPrediction/Runtime/RunTurnProbe.cs) · [foot planting](Source/2025/FootIKStateMachine/FootIK/GroundedState.cs) · [rig comparison](Source/Modules/Movement_HFSM/Editor/HumanoidRigProbe.cs)

## AI-Assisted Development

This research incorporates the use of generative and agentic AI
tools, primarily ChatGPT and Codex, as part of an iterative
development workflow.

AI assistance was used throughout various stages of development,
including:

- Exploration and comparison of implementation approaches.
- Software architecture and system design discussions.
- Code generation, modification, and refactoring.
- Debugging and investigation of unexpected behaviour.
- Development of diagnostic and visualisation tools.
- Technical documentation and repository organisation.

The extent of AI involvement varies between implementations,
with some components containing substantial AI-generated code.

I determined the research objectives, defined the desired
character behaviour, and conducted experiments within Unity.
Through repeated testing, observation, and evaluation, I
identified limitations and directed subsequent revisions to
the implementation.

An important aspect of this research is understanding the
relationship between technical implementation, animation
quality, artistic intent, and player experience.

The source code presented here reflects an ongoing learning
and research process, including both independently developed
and AI-assisted implementations.

## 01 · Locomotion and direction changes

In the current controller, movement states drive predefined Animator transitions. I tested a rapid forward → back → forward input sequence and found that a second change can arrive while the previous turn is still playing. To investigate when a turn should start, I separated the decision to request a turn from animation playback.

### Trace a landing through the code

1. [StateMachine](Source/Modules/Movement_HFSM/Runtime/StateMachine/StateMachine.cs) forwards input, physics updates and animation events to the active state. [PlayerMovementStateMachine](Source/Modules/Movement_HFSM/Runtime/Characters/Player/StateMachines/Movement/PlayerMovementStateMachine.cs) creates the player states and their shared data.
2. [PlayerFallingState](Source/Modules/Movement_HFSM/Runtime/Characters/Player/StateMachines/Movement/States/Airborne/PlayerFallingState.cs) checks the drop distance at ground contact. A short drop leads to a light landing. For longer falls, movement input and gait determine whether the character lands hard or rolls.
3. [PlayerLightLandingState](Source/Modules/Movement_HFSM/Runtime/Characters/Player/StateMachines/Movement/States/Grounded/Landing/PlayerLightLandingState.cs) preserves horizontal velocity when movement input is held. An animation event can resume movement. A second path checks for held input after 0.10 seconds so recovery does not depend entirely on the event.

### Investigating turns and stops

When adaptive stopping is enabled, [Player](Source/Modules/Movement_HFSM/Runtime/Characters/Player/Player.cs) chooses a light, medium or hard stop using the lower of current planar speed and recent motion along the current direction. This limits the effect of a brief speed spike.

![Blue path shows current state transitions. Orange path shows proposed hybrid animation selection.](Figures/HFSM-White.png)

The orange path is a proposal. **Trajectory prediction already runs as a diagnostic.** Motion matching has yet to select poses in this controller.

| Source | What to look for |
| --- | --- |
| [MovementTrajectoryPreview](Source/Modules/TrajectoryPrediction/Runtime/MovementTrajectoryPreview.cs) | Five samples at 0.2-second intervals show where continued input or braking could take the character on flat ground. |
| [RunTurnProbe](Source/Modules/TrajectoryPrediction/Runtime/RunTurnProbe.cs) | Compares camera-relative input with predicted motion, waits for a stable direction and records a turn request in 45° increments. It does not play a clip. |
| [SeamSupport](Source/Modules/Movement_HFSM/Runtime/Characters/Player/StateMachines/Movement/States/SeamSupport.cs) | Checks both sides of a narrow gap before accepting ground support. The fallback assumes nearly level surfaces and can still miss irregular edges. |

## 02 · Foot contact on slopes

In an earlier prototype, I used ground raycasts to position IK targets and align the feet with a slope. A foot should hold its contact point while the other swings forward.

![Schematic side view of a foot above a slope and the corrected sole on the same slope](Figures/Foot-IK-White.png)

[GroundedState](Source/2025/FootIKStateMachine/FootIK/GroundedState.cs) uses separate thresholds for planting (0.65) and releasing (0.30). Between them, the previous contact state normally persists. Ground loss and step-up checks can override that decision. [FootIKContext](Source/2025/FootIKStateMachine/FootIK/FootIKContext.cs) stores each locked target’s world position and rotation independently.

This prototype is separate from the current movement experiment. Both figures are explanatory diagrams.

The [environment interaction prototype](Source/2025/EnvironmentalInteractionStateMachine/EnvironmentInteractions/EnvironmentInteractionStateMachine.cs) is a separate earlier experiment with approach, touch and reset states. It shares the generic state framework with Foot IK.

## 03 · Diagnosing animation problems

- [HumanoidRigProbe](Source/Modules/Movement_HFSM/Editor/HumanoidRigProbe.cs) compares the same clip across two Humanoid avatars at 61 sample points with Foot IK disabled. Normalized hip travel helps distinguish differences in motion from differences in leg length.
- [FootCurveMonitor](Source/Modules/Movement_HFSM/Editor/FootCurveMonitor.cs) checks the left and right foot curves and Animator parameters. Its optional repair button adds missing float parameters to the shared base controller.

## Next experiment

Replay the same reversal sequence with the existing transitions and a hybrid controller. Keep the avatar, input timing and ground fixed. Compare time to reverse travel direction and horizontal foot drift during planted frames. These are planned measurements. No performance advantage has been established.

[Implementation notes and dependencies](NOTES.md) · [Tutorials and research references](REFERENCES.md)
