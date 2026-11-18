using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

// The content library (GDD §9.1): every weapon, passive item and enemy in the game.
// The run's item pool and the Collection screen both read it, so new content is a new asset added here, not new code.
[CreateAssetMenu(fileName = "ContentDatabase", menuName = "Vampire Disco/Content Database")]
public class ContentDatabase : ScriptableObject
{
    [SerializeField] List<WeaponDataSO> weapons = new List<WeaponDataSO>();
    [SerializeField] List<PassiveItemSO> passives = new List<PassiveItemSO>();
    [Tooltip("Enemies and bosses.")]
    [SerializeField] List<EnemySO> enemies = new List<EnemySO>();

    public IReadOnlyList<WeaponDataSO> Weapons => weapons;
    public IReadOnlyList<PassiveItemSO> Passives => passives;
    public IReadOnlyList<EnemySO> Enemies => enemies;

    // Ids are unique across all three lists: the Collection's unlocks are keyed by id.
    void OnValidate()
    {
        var owners = new Dictionary<string, Object>();
        Check(weapons, w => w.id, owners);
        Check(passives, p => p.id, owners);
        Check(enemies, e => e.id, owners);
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
