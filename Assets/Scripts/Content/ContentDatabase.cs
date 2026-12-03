using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

// The content library (GDD §9.1): every weapon, weapon evolution, passive item and enemy in the game.
// The run's item pool and the Collection screen both read it, so new content is a new asset added here, not new code.
[CreateAssetMenu(fileName = "ContentDatabase", menuName = "Vampire Disco/Content Database")]
public class ContentDatabase : ScriptableObject
{
    [Tooltip("Weapons the run may offer as new.")]
    [SerializeField] List<WeaponDataSO> weapons = new List<WeaponDataSO>();
    [Tooltip("Evolved weapons (GDD §6). Never offered as new; a weapon in the list above links to each one.")]
    [SerializeField] List<WeaponDataSO> evolutions = new List<WeaponDataSO>();
    [SerializeField] List<PassiveItemSO> passives = new List<PassiveItemSO>();
    [Tooltip("Enemies and bosses.")]
    [SerializeField] List<EnemySO> enemies = new List<EnemySO>();

    public IReadOnlyList<WeaponDataSO> Weapons => weapons;
    public IReadOnlyList<WeaponDataSO> Evolutions => evolutions;
    public IReadOnlyList<PassiveItemSO> Passives => passives;
    public IReadOnlyList<EnemySO> Enemies => enemies;

    // The weapon that evolves into `evolution`, or null.
    public WeaponDataSO EvolvesFrom(WeaponDataSO evolution)
    {
        if (evolution == null) return null;
        foreach (WeaponDataSO weapon in weapons)
            if (weapon != null && weapon.evolution == evolution) return weapon;
        return null;
    }

    // Ids are unique across all lists: the Collection's unlocks are keyed by id.
    void OnValidate()
    {
        var owners = new Dictionary<string, Object>();
        Check(weapons, w => w.id, owners);
        Check(evolutions, w => w.id, owners);
        Check(passives, p => p.id, owners);
        Check(enemies, e => e.id, owners);

        foreach (WeaponDataSO evolution in evolutions)
            if (evolution != null && EvolvesFrom(evolution) == null)
                Debug.LogWarning($"ContentDatabase: no weapon evolves into '{evolution.name}'.", this);
    }

    void Check<T>(List<T> list, Func<T, string> idOf, Dictionary<string, Object> owners) where T : Object
    {
        for (int i = 0; i < list.Count; i++)
        {
            T entry = list[i];
            if (entry == null)
            {
                Debug.LogWarning($"ContentDatabase: empty {typeof(T).Name} entry at index {i}.", this);
                continue;
            }

            string id = idOf(entry);
            if (string.IsNullOrEmpty(id))
            {
                Debug.LogWarning($"ContentDatabase: '{entry.name}' has no id.", this);
                continue;
            }

            if (!owners.TryGetValue(id, out Object owner))
                owners.Add(id, entry);
            else if (owner == entry)
                Debug.LogWarning($"ContentDatabase: '{entry.name}' is listed twice.", this);
            else
                Debug.LogWarning($"ContentDatabase: duplicate id '{id}' on '{owner.name}' and '{entry.name}'.", this);
        }
    }
}
