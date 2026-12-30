using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Sirenix.OdinInspector;

namespace GenshinImpactMovementSystem
{
    [CreateAssetMenu(fileName = "Player", menuName = "Custom/Characters/Player")]
    
    public class PlayerSO : ScriptableObject
    {
        [field: TabGroup("Tuning", "Grounded"), InlineProperty, HideLabel]
        [field : SerializeField] public PlayerGroundedData GroundedData {get; private set;}
        [field: TabGroup("Tuning", "Airborne"), InlineProperty, HideLabel]
        [field : SerializeField] public PlayerAirborneData AirborneData {get; private set;}
    }
}
