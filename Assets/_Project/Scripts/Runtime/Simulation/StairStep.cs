using UnityEngine;

namespace Airerage.Runtime.Simulation
{
    /// <summary>
    /// この地形（同じ GameObject のコライダー）は階段の 1 段であることを示す（歩いて当たると乗り越え、下りでは段の上の面へ下ろす。
    /// BoxTerrain の step・KinematicMotor.StepUpHeight。からくり屋敷の太鼓橋。2026-12-08 の要望）。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StairStep : MonoBehaviour
    {
    }
}
