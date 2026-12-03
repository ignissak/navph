using System;
using UnityEngine;

// Kostlivčí poklad (GDD §8): summons allied skeletons that throw bones at enemies.
// `levels` only carries the card text and the max level; the squad numbers per level are
// in `squadLevels`. SkeletonSquad on the player runs the skeletons.
[CreateAssetMenu(fileName = "SkeletonTreasure", menuName = "Vampire Disco/Skeleton Treasure")]
public class SkeletonTreasureSO : PassiveItemSO
{
    [Serializable]
    public struct SquadLevel
    {
        [Tooltip("Seconds until the next skeleton while fewer than the max are out.")]
        public float spawnInterval;
        public int maxAlive;
        [Tooltip("Seconds between two bones of one skeleton.")]
        public float throwInterval;
    }

    [Header("Skeletons")]
    [Tooltip("Index 0 is level 1. Same length as `levels`.")]
    public SquadLevel[] squadLevels = new SquadLevel[0];
    [Tooltip("Seconds before a skeleton falls apart.")]
    public float lifetime = 20f;
    [Tooltip("Skeleton HP as a share of the player's max HP when it spawns.")]
    [Range(0f, 1f)] public float hpShare = 0.1f;
    public float moveSpeedPx = 60f;
    [Tooltip("Non-boss enemies this close to a skeleton (px) go for it instead of the player.")]
    public float lurePx = 100f;

    [Header("Bones")]
    public float boneDamage = 4f;
    [Tooltip("Throw range, units. The range passive scales it.")]
    public float throwRange = 4f;
    public float boneSpeedPx = 160f;

    [Header("Prefabs")]
    [Tooltip("Needs an AllySkeleton component.")]
    public GameObject skeletonPrefab;
    [Tooltip("Needs an AllyBone component.")]
    public GameObject bonePrefab;

    public SquadLevel SquadAt(int level)
    {
        if (squadLevels == null || squadLevels.Length == 0) return default;
        return squadLevels[Mathf.Clamp(level - 1, 0, squadLevels.Length - 1)];
    }

    protected override void OnValidate()
    {
        base.OnValidate();
        int squad = squadLevels != null ? squadLevels.Length : 0;
        if (squad != MaxLevel)
            Debug.LogWarning($"Skeleton treasure '{id}' has {squad} squad levels but {MaxLevel} levels.", this);
    }
}
