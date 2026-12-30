using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GenshinImpactMovementSystem
{
    public enum SprintInputMode { Hold = 0, PressOnce = 1 }

    [Serializable]
    public class PlayerSprintData
    {
        [field : SerializeField] [field : Range(1f, 3f)] public float SpeedModifier {get; private set;} = 1.7f;
        [field: SerializeField]
        [field: Tooltip("Hold: release Sprint to run. Press Once: sprint until movement stops. Both start with Dash.")]
        public SprintInputMode SprintMode { get; set; } = SprintInputMode.Hold;
        [field : SerializeField] [field : Range(0f, 2f)] public float RunToWalkTime {get; private set;} = 0.5f;
    }
}
