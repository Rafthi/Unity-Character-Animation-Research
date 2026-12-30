using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GenshinImpactMovementSystem
{
    [Serializable]
    public class PlayerTriggerColliderData
    {
        [field : SerializeField] public BoxCollider GroundCheckCollider {get; private set;}

        [field: SerializeField, Range(0f, 0.8f)]
        [field: Tooltip("Maximum flat gap span in metres. Zero disables seam support.")]
        public float MaxGapWidth { get; private set; } = 0.40f;

        public Vector3 GroundCheckColliderExtents {get; private set;}

        public void Initialize()
        {
            GroundCheckColliderExtents = GroundCheckCollider.bounds.extents;
        }
    }
}
