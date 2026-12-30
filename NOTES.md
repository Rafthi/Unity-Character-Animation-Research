# Reading the source

This is a code review collection. Importing the whole Source folder into an empty project will produce missing-type errors.

| Folder | Required context |
| --- | --- |
| Editor | Unity Editor. FootCurveMonitor uses Unity APIs. HumanoidRigProbe also requires Odin Inspector, Humanoid avatars and a clip. |
| Movement | The original Player component, its ground forecast, collider data, layers and movement state. The preview and turn probe also use Odin Inspector. |
| FootIK | Earlier prototype using Unity Animation Rigging. GroundedState relies on the omitted FootIKState, FootIKStateMachine and shared state framework. The scene supplies IK targets, foot curves and constraints. |

## How I would test the reversal

1. Fix the camera and accelerate forward on a flat surface until the run state is active.
2. Reverse input, then return to forward before the first turn completes. Repeat with a longer gap between presses.
3. Record the input, predicted heading, turn request and actual velocity separately. A request alone does not establish that a clip played.
4. For a future comparison, measure the interval from input reversal until velocity along the requested axis becomes positive. Mark interrupted trials separately if the next input arrives first.
5. For each planted interval, measure maximum horizontal distance from the initial contact position. Use the same contact definition for both controllers.

## Scope and attribution

The selection preserves the project namespaces. It omits tutorial assets, proprietary packages, the base movement framework, art and project settings. Development included AI assistance with implementation and debugging. See [references](REFERENCES.md) for the educational starting points and comparison projects. Third-party dependencies remain subject to their own terms.
