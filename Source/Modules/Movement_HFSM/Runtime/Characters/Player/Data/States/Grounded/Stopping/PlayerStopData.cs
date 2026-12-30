using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GenshinImpactMovementSystem
{
    [Serializable]
    public class PlayerStopData
    {
        [field : SerializeField] [field : Range(0f, 15f)] public float LightDeceleratingForce {get; private set;} = 5f;
        [field : SerializeField] [field : Range(0f, 15f)] public float MediumDeceleratingForce {get; private set;} = 6.5f;
        [field : SerializeField] [field : Range(0f, 15f)] public float HardDeceleratingForce {get; private set;} = 5f;
    }
}
