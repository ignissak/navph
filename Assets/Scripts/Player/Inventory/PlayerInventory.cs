using System;
using System.Collections.Generic;
using UnityEngine;

// Owns the player's equipped weapons and passive items, bound by slot index, and
// answers what the start-of-run / level-up screens may offer (GDD §3.3).
// Also the weapons' modifier source: passives aggregate into WeaponModifiers here.
public class PlayerInventory : MonoBehaviour, IWeaponModifierSource
{
  [Tooltip("Active items slot count")]
  [SerializeField] public int activeItemsSlotCount = 4;

  [Tooltip("Passive items slot count")]
  [SerializeField] public int passiveItemsSlotCount = 4;

  [Tooltip("Weapons are instantiated as children of this. Defaults to this transform.")]
  public Transform weaponRoot;

  [Tooltip("Every weapon that may be offered, at run start and on level-up.")]
  public List<WeaponDataSO> weaponPool = new List<WeaponDataSO>();

  [Tooltip("Every passive item that may be offered on level-up.")]
  public List<PassiveItemSO> passivePool = new List<PassiveItemSO>();

  [Tooltip("Equipped at every run start before the offer, outside it (GDD §2.2). Empty = none.")]
  public WeaponDataSO startingWeapon;

  [Tooltip("Weapons offered at run start; the player picks one.")]
  public int startingOfferCount = 3;

  Weapon[] weapons;
  PassiveItem[] passives;
  WeaponModifiers weaponModifiers = WeaponModifiers.Default;
  PlayerModifiers playerModifiers = PlayerModifiers.Default;
  IMovementState movement;

  // (kind, slot index): the slot got a new item or its item changed level.
  public event Action<SlotKind, int> SlotChanged;
  // Passive contribution changed (item taken, levelled, groove stack).
  public event Action ModifiersChanged;

  public WeaponModifiers Modifiers => weaponModifiers;
  public PlayerModifiers PlayerModifiers => playerModifiers;

  void Awake()
  {
    movement = GetComponent<IMovementState>();
    EnsureSlots();
  }

  // Lazy so EditMode tests (no Awake) can set slot counts after AddComponent.
  void EnsureSlots()
  {
    if (weapons == null) weapons = new Weapon[Mathf.Max(0, activeItemsSlotCount)];
    if (passives == null) passives = new PassiveItem[Mathf.Max(0, passiveItemsSlotCount)];
  }

  public int SlotCount(SlotKind kind)
  {
    EnsureSlots();
    return kind == SlotKind.Active ? weapons.Length : passives.Length;
  }

  public Weapon GetWeapon(int slot)
  {
    EnsureSlots();
    return slot >= 0 && slot < weapons.Length ? weapons[slot] : null;
  }

  public PassiveItem GetPassive(int slot)
  {
    EnsureSlots();
    return slot >= 0 && slot < passives.Length ? passives[slot] : null;
  }

  public bool Has(WeaponDataSO data) => SlotOf(data) >= 0;
  public bool Has(PassiveItemSO data) => SlotOf(data) >= 0;

  // 0 when not owned.
  public int LevelOf(WeaponDataSO data)
  {
    int slot = SlotOf(data);
    return slot >= 0 ? weapons[slot].Level : 0;
  }

  public int LevelOf(PassiveItemSO data)
  {
    int slot = SlotOf(data);
    return slot >= 0 ? passives[slot].Level : 0;
  }

  int SlotOf(WeaponDataSO data)
  {
    EnsureSlots();
    if (data == null) return -1;
    for (int i = 0; i < weapons.Length; i++)
      if (weapons[i] != null && weapons[i].data == data) return i;
    return -1;
  }

  int SlotOf(PassiveItemSO data)
  {
    EnsureSlots();
    if (data == null) return -1;
    for (int i = 0; i < passives.Length; i++)
      if (passives[i] != null && passives[i].Data == data) return i;
    return -1;
  }

  int FreeSlot(SlotKind kind)
  {
    EnsureSlots();
    if (kind == SlotKind.Active)
    {
      for (int i = 0; i < weapons.Length; i++) if (weapons[i] == null) return i;
    }
    else
    {
      for (int i = 0; i < passives.Length; i++) if (passives[i] == null) return i;
    }
    return -1;
  }

  // Equips at level 1 into the first free active slot.
  public bool Equip(WeaponDataSO data)
  {
    if (!IsOfferable(data) || Has(data)) return false;
    int slot = FreeSlot(SlotKind.Active);
    if (slot < 0 || !Spawn(data, slot)) return false;
    SlotChanged?.Invoke(SlotKind.Active, slot);
    return true;
  }

  // GDD §6: an owned weapon at max level evolves while its evolution passive is owned (any level).
  public bool CanEvolve(WeaponDataSO data)
  {
    if (data == null || !data.HasEvolution) return false;
    int slot = SlotOf(data);
    return slot >= 0 && weapons[slot].Level >= data.MaxLevel
      && IsOfferable(data.evolution) && !Has(data.evolution) && Has(data.evolutionPassive);
  }

  // Replaces the weapon with its evolution at level 1 in the same slot; the passive stays.
  public bool Evolve(WeaponDataSO data)
  {
    if (!CanEvolve(data)) return false;
    int slot = SlotOf(data);
    Weapon old = weapons[slot];
    if (!Spawn(data.evolution, slot)) return false;

    // Inactive at once so it cannot fire again before the deferred Destroy.
    old.gameObject.SetActive(false);
    if (Application.isPlaying) Destroy(old.gameObject);
    else DestroyImmediate(old.gameObject);
    SlotChanged?.Invoke(SlotKind.Active, slot);
    return true;
  }

  // Instantiates the weapon into the slot at level 1. False (slot untouched) for a prefab without a Weapon.
  bool Spawn(WeaponDataSO data, int slot)
  {
    GameObject instance = Instantiate(data.weaponPrefab, weaponRoot != null ? weaponRoot : transform);
    instance.transform.localPosition = Vector3.zero;
    instance.name = string.IsNullOrEmpty(data.displayName) ? data.id : data.displayName;

    Weapon weapon = instance.GetComponent<Weapon>();
    if (weapon == null)
    {
      // A prefab without a Weapon would otherwise burn a slot doing nothing all run.
      Debug.LogError($"PlayerInventory: prefab for '{data.id}' has no Weapon component.", data);
      DestroyImmediate(instance);
      return false;
    }

    weapon.data = data;
    weapon.Initialize(transform, this, 1);
    weapons[slot] = weapon;
    weapon.LevelChanged += _ => SlotChanged?.Invoke(SlotKind.Active, slot);
    return true;
  }

  // Equips at level 1 into the first free passive slot; applies immediately.
  public bool Equip(PassiveItemSO data)
  {
    if (!IsOfferable(data) || Has(data)) return false;
    int slot = FreeSlot(SlotKind.Passive);
    if (slot < 0) return false;

    PassiveItem item = data.CreateItem();
    passives[slot] = item;
    item.LevelChanged += _ =>
    {
      RecomputeModifiers();
      SlotChanged?.Invoke(SlotKind.Passive, slot);
    };
    RecomputeModifiers();
    SlotChanged?.Invoke(SlotKind.Passive, slot);
    return true;
  }

  // No-op (false) when not owned or already at max level.
  public bool Upgrade(WeaponDataSO data)
  {
    int slot = SlotOf(data);
    return slot >= 0 && weapons[slot].LevelUp();
  }

  public bool Upgrade(PassiveItemSO data)
  {
    int slot = SlotOf(data);
    return slot >= 0 && passives[slot].LevelUp();
  }

  // Applies a card from RollChoices / RollStartingWeapons.
  public bool Take(in ItemChoice choice)
  {
    if (choice.IsEvolution) return Evolve(choice.EvolvesFrom);
    if (choice.Weapon != null) return choice.IsNew ? Equip(choice.Weapon) : Upgrade(choice.Weapon);
    if (choice.Passive != null) return choice.IsNew ? Equip(choice.Passive) : Upgrade(choice.Passive);
    return false;
  }

  // Level-up cards: up to n distinct entries drawn from
  //  - unowned, not yet evolved weapons from the pool, if an active slot is free
  //  - owned weapons below max level (upgrade), or at max level and able to evolve
  //  - unowned passives, if a passive slot is free
  //  - owned passives below max level (upgrade)
  // Fewer than n candidates returns them all; none returns an empty list.
  public List<ItemChoice> RollChoices(int n, System.Random rng)
  {
    if (rng == null) throw new ArgumentNullException(nameof(rng));
    var candidates = new List<ItemChoice>();

    if (FreeSlot(SlotKind.Active) >= 0)
      for (int i = 0; i < weaponPool.Count; i++)
      {
        WeaponDataSO data = weaponPool[i];
        if (IsOfferable(data) && !Has(data) && !IsEvolved(data) && !Contains(candidates, data))
          candidates.Add(new ItemChoice(data, 0));
      }

    // Owned slots rather than the pool: an evolved weapon is in no pool but may still level up.
    for (int i = 0; i < weapons.Length; i++)
    {
      Weapon weapon = weapons[i];
      if (weapon == null || weapon.data == null) continue;
      if (weapon.CanLevelUp) candidates.Add(new ItemChoice(weapon.data, weapon.Level));
      else if (CanEvolve(weapon.data)) candidates.Add(ItemChoice.Evolution(weapon.data));
    }

    bool passiveSlotFree = FreeSlot(SlotKind.Passive) >= 0;
    for (int i = 0; i < passivePool.Count; i++)
    {
      PassiveItemSO data = passivePool[i];
      if (!IsOfferable(data) || Contains(candidates, data)) continue;
      int level = LevelOf(data);
      if (level == 0 ? passiveSlotFree : level < data.MaxLevel)
        candidates.Add(new ItemChoice(data, level));
    }

    return Draw(candidates, n, rng);
  }

  // Run-start offer: up to n distinct unowned weapons.
  public List<ItemChoice> RollStartingWeapons(int n, System.Random rng)
  {
    if (rng == null) throw new ArgumentNullException(nameof(rng));
    var candidates = new List<ItemChoice>();
    if (FreeSlot(SlotKind.Active) < 0) return candidates;

    for (int i = 0; i < weaponPool.Count; i++)
    {
      WeaponDataSO data = weaponPool[i];
      if (IsOfferable(data) && !Has(data) && !IsEvolved(data) && !Contains(candidates, data))
        candidates.Add(new ItemChoice(data, 0));
    }
    return Draw(candidates, n, rng);
  }

  // Partial Fisher-Yates: the first k entries become a uniform random k-subset.
  static List<ItemChoice> Draw(List<ItemChoice> candidates, int n, System.Random rng)
  {
    int k = Mathf.Clamp(n, 0, candidates.Count);
    for (int i = 0; i < k; i++)
    {
      int j = rng.Next(i, candidates.Count);
      (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
    }
    candidates.RemoveRange(k, candidates.Count - k);
    return candidates;
  }

  // Duplicate pool entries must not become duplicate cards.
  static bool Contains(List<ItemChoice> candidates, UnityEngine.Object item)
  {
    for (int i = 0; i < candidates.Count; i++)
      if (candidates[i].Item == item) return true;
    return false;
  }

  // The weapon was replaced by its evolution this run; it is not offered again.
  bool IsEvolved(WeaponDataSO data) => data.evolution != null && Has(data.evolution);

  // A levelless weapon/passive or a weapon without a prefab would burn a slot forever.
  static bool IsOfferable(WeaponDataSO data) => data != null && data.MaxLevel > 0 && data.weaponPrefab != null;
  static bool IsOfferable(PassiveItemSO data) => data != null && data.MaxLevel > 0;

  void Update() => TickPassives(Time.deltaTime, movement != null && movement.IsMoving);

  // Separated from Update() so tests can step it directly.
  public void TickPassives(float dt, bool isMoving)
  {
    if (dt <= 0f) return; // paused
    EnsureSlots();
    bool changed = false;
    for (int i = 0; i < passives.Length; i++)
      if (passives[i] != null && passives[i].Tick(dt, isMoving)) changed = true;
    if (changed) RecomputeModifiers();
  }

  void RecomputeModifiers()
  {
    WeaponModifiers weapon = WeaponModifiers.Default;
    PlayerModifiers player = PlayerModifiers.Default;
    for (int i = 0; i < passives.Length; i++)
      passives[i]?.Contribute(ref weapon, ref player);
    weaponModifiers = weapon;
    playerModifiers = player;
    ModifiersChanged?.Invoke();
  }

  // Replaces the offer pools, e.g. with the content database's lists before the run starts.
  public void SetPools(IEnumerable<WeaponDataSO> weapons, IEnumerable<PassiveItemSO> passiveItems)
  {
    weaponPool = new List<WeaponDataSO>(weapons);
    passivePool = new List<PassiveItemSO>(passiveItems);
    WarnIfPoolTooSmall(weaponPool, this);
  }

  // An empty pool is filled at run start (SetPools), so only an authored one is checked here.
  void OnValidate()
  {
    activeItemsSlotCount = Mathf.Max(1, activeItemsSlotCount);
    passiveItemsSlotCount = Mathf.Max(0, passiveItemsSlotCount);
    startingOfferCount = Mathf.Max(1, startingOfferCount);
    if (weaponPool.Count > 0) WarnIfPoolTooSmall(weaponPool, this);
  }

  // Content guard: a pool no bigger than the run-start offer leaves nothing new to
  // offer on level-up once the start pick is made. Public so the pool's source can
  // run it at edit time.
  public void WarnIfPoolTooSmall(IEnumerable<WeaponDataSO> pool, UnityEngine.Object context)
  {
    var distinct = new HashSet<WeaponDataSO>();
    foreach (WeaponDataSO data in pool)
      if (IsOfferable(data)) distinct.Add(data);
    if (distinct.Count <= startingOfferCount)
      Debug.LogWarning(
        $"PlayerInventory: weapon pool has {distinct.Count} usable weapon(s) but the run start offers {startingOfferCount}; " +
        "the pool must be larger or nothing new can be offered later.", context);
  }
}
