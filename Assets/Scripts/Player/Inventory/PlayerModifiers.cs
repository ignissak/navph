using System;

// Player-side stats written by passive items (GDD §8). Neutral by default.
// Read by player stats / movement / pickup magnet.
[Serializable]
public struct PlayerModifiers
{
    public float xpGainMult;
    public float armor;         // flat damage reduction per hit
    public float moveSpeedMult;
    public float magnetMult;

    public static PlayerModifiers Default => new PlayerModifiers
    {
        xpGainMult = 1f,
        armor = 0f,
        moveSpeedMult = 1f,
        magnetMult = 1f
    };
}
