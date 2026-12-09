using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// Sound System, the Boom Box's evolution with Range Boost (GDD §6): the Boom Box pulse, and every
// activation also drops a speaker where the player stands that pulses on its own (BoomBoxSpeaker).
// It has one level and no upgrades. Level fields as Boom Box, plus `count` = speakers out at once
// (a new one replaces the oldest), `lifetime` = seconds a speaker stays, `tickInterval` = seconds
// between its pulses. A speaker's pulse has the player's damage and radius (`area`, scaled by the
// range passive) but no knockback, so it does not scatter enemies away from the player's ring.
// A combo drops a speaker whose every pulse crits.
public class SoundSystemWeapon : BoomBoxWeapon
{
    [SerializeField] BoomBoxSpeaker speakerPrefab;
    [Tooltip("Speakers created up front: the level's count plus one fading out.")]
    [SerializeField] int speakerPrewarm = 4;

    readonly List<BoomBoxSpeaker> speakers = new List<BoomBoxSpeaker>();

    ObjectPool<BoomBoxSpeaker> speakerPool;
    bool loggedMissingSpeaker;

    ObjectPool<BoomBoxSpeaker> SpeakerPool => speakerPool ??= new ObjectPool<BoomBoxSpeaker>(
        CreateSpeaker,
        speaker => speaker.gameObject.SetActive(true),
        speaker => speaker.gameObject.SetActive(false),
        speaker => { if (speaker != null) Destroy(speaker.gameObject); },
        collectionCheck: false,
        defaultCapacity: 4);

    protected override void Awake()
    {
        base.Awake();
        if (speakerPrefab == null) return;
        var warm = new BoomBoxSpeaker[Mathf.Max(0, speakerPrewarm)];
        for (int i = 0; i < warm.Length; i++) warm[i] = SpeakerPool.Get();
        for (int i = 0; i < warm.Length; i++) SpeakerPool.Release(warm[i]);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        speakerPool?.Clear();
    }

    BoomBoxSpeaker CreateSpeaker()
    {
        // Not parented to the player: the speaker stays where it was dropped.
        BoomBoxSpeaker speaker = Instantiate(speakerPrefab);
        speaker.gameObject.SetActive(false);
        return speaker;
    }

    protected override void Fire(in WeaponStats stats, float damageMultiplier)
    {
        base.Fire(stats, damageMultiplier);
        if (pulsePrefab == null) return; // logged by the Boom Box
        if (speakerPrefab == null)
        {
            if (!loggedMissingSpeaker)
            {
                loggedMissingSpeaker = true;
                Debug.LogError($"SoundSystemWeapon '{name}' has no speaker prefab.", this);
            }
            return;
        }

        Transform center = Owner != null ? Owner : transform;
        DamageInfo hit = ResolveHit(stats.damage, damageMultiplier, IsComboShot, 0f, center.gameObject);
        var drop = new SpeakerDrop(Pool, hit, stats.area, stats.duration, stats.lifetime, stats.tickInterval, enemyMask);
        if (!drop.IsValid || stats.count <= 0) return;

        for (int i = speakers.Count - 1; i >= 0; i--)
            if (speakers[i] == null || !speakers[i].IsActive) speakers.RemoveAt(i);
        // Oldest first: the list is in drop order.
        while (speakers.Count >= stats.count)
        {
            speakers[0].Stop();
            speakers.RemoveAt(0);
        }

        BoomBoxSpeaker speaker = SpeakerPool.Get();
        speaker.Play(SpeakerPool, center.position, drop);
        speakers.Add(speaker);
    }
}
