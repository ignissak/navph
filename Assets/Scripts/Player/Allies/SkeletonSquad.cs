using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// Runs Kostlivčí poklad (GDD §8) for the player. Once the item is taken a skeleton appears
// at once, then one every `spawnInterval` while fewer than `maxAlive` are out. A skeleton
// that dies or falls apart frees its spot. Skeletons and bones are pooled.
[RequireComponent(typeof(PlayerInventory), typeof(PlayerStats))]
public class SkeletonSquad : MonoBehaviour
{
  const float SlotDistance = 1.1f; // units from the player

  PlayerInventory inventory;
  PlayerStats stats;
  PassiveItem item;
  SkeletonTreasureSO data;
  readonly List<AllySkeleton> alive = new List<AllySkeleton>();
  // Every skeleton and bone made, pooled or out. They are not parented to the player.
  readonly List<GameObject> spawned = new List<GameObject>();
  ObjectPool<AllySkeleton> skeletons;
  ObjectPool<AllyBone> bones;
  LayerMask enemyMask;
  float spawnTimer;
  bool spawnedFirst;

  public int AliveCount => alive.Count;
  public IReadOnlyList<AllySkeleton> Alive => alive;
  public LayerMask EnemyMask => enemyMask;
  public float ThrowInterval => data != null ? data.SquadAt(item.Level).throwInterval : 0f;
  public float ThrowRange => data != null ? data.throwRange * inventory.Modifiers.areaMult : 0f;

  void Awake()
  {
    inventory = GetComponent<PlayerInventory>();
    stats = GetComponent<PlayerStats>();
    enemyMask = LayerMask.GetMask(Enemy.LayerName);
  }

  void OnEnable()
  {
    inventory.SlotChanged += OnSlotChanged;
    stats.Died += OnDied;
  }

  void OnDisable()
  {
    inventory.SlotChanged -= OnSlotChanged;
    stats.Died -= OnDied;
  }

  // The pools only hold what is back in them, so the ones still out go here too.
  void OnDestroy()
  {
    for (int i = 0; i < spawned.Count; i++)
      if (spawned[i] != null) Destroy(spawned[i]);
    spawned.Clear();
    alive.Clear();
  }

  void OnDied()
  {
    for (int i = alive.Count - 1; i >= 0; i--) alive[i].FallApart();
  }

  void OnSlotChanged(SlotKind kind, int slot)
  {
    if (kind != SlotKind.Passive || item != null) return;
    PassiveItem taken = inventory.GetPassive(slot);
    if (taken == null || !(taken.Data is SkeletonTreasureSO treasure)) return;
    if (treasure.skeletonPrefab == null || treasure.bonePrefab == null)
    {
      Debug.LogError("SkeletonSquad: the skeleton treasure needs a skeleton and a bone prefab.", treasure);
      return;
    }
    item = taken;
    data = treasure;
    CreatePools();
  }

  void Update()
  {
    float dt = Time.deltaTime;
    if (item == null || dt <= 0f || stats.IsDead) return;

    SkeletonTreasureSO.SquadLevel level = data.SquadAt(item.Level);
    if (alive.Count >= level.maxAlive)
    {
      spawnTimer = 0f;
      return;
    }
    spawnTimer += dt;
    if (spawnedFirst && spawnTimer < level.spawnInterval) return;
    spawnTimer = 0f;
    spawnedFirst = true;
    Spawn();
  }

  void Spawn()
  {
    int slot = FreeSlot();
    AllySkeleton skeleton = skeletons.Get();
    alive.Add(skeleton);
    Vector2 at = (Vector2)transform.position + SlotOffset(slot);
    skeleton.Play(this, slot, at, stats.MaxHp * data.hpShare, data.lifetime,
      data.moveSpeedPx / EnemySO.PixelsPerUnit, data.lurePx / EnemySO.PixelsPerUnit);
  }

  // Lowest slot no living skeleton holds.
  int FreeSlot()
  {
    for (int slot = 0; ; slot++)
    {
      bool taken = false;
      for (int i = 0; i < alive.Count; i++) if (alive[i].Slot == slot) taken = true;
      if (!taken) return slot;
    }
  }

  // Spots around the player, a quarter turn apart.
  public Vector2 SlotOffset(int slot)
  {
    float angle = (45f + 90f * slot) * Mathf.Deg2Rad;
    return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * SlotDistance;
  }

  public void ThrowBone(AllySkeleton thrower, Vector2 from, Vector2 to)
  {
    var hit = new DamageInfo(data.boneDamage, DamageKind.Normal, false, 0f, thrower.gameObject);
    bones.Get().Launch(bones, from, to, data.boneSpeedPx / EnemySO.PixelsPerUnit, hit, enemyMask);
  }

  internal void Release(AllySkeleton skeleton)
  {
    alive.Remove(skeleton);
    skeletons.Release(skeleton);
  }

  void CreatePools()
  {
    skeletons = new ObjectPool<AllySkeleton>(
      () => Create<AllySkeleton>(data.skeletonPrefab),
      s => s.gameObject.SetActive(true),
      s => s.gameObject.SetActive(false),
      s => { if (s != null) Destroy(s.gameObject); },
      collectionCheck: false,
      defaultCapacity: 4);
    bones = new ObjectPool<AllyBone>(
      () => Create<AllyBone>(data.bonePrefab),
      b => b.gameObject.SetActive(true),
      b => b.gameObject.SetActive(false),
      b => { if (b != null) Destroy(b.gameObject); },
      collectionCheck: false,
      defaultCapacity: 8);

    // Warm up for the top level: max skeletons and a couple of bones each.
    int most = 0;
    foreach (var level in data.squadLevels) most = Mathf.Max(most, level.maxAlive);
    Prewarm(skeletons, most);
    Prewarm(bones, most * 2);
  }

  T Create<T>(GameObject prefab) where T : Component
  {
    // Not parented to the player: skeletons walk and bones fly on their own.
    GameObject go = Instantiate(prefab);
    spawned.Add(go);
    go.SetActive(false);
    return go.GetComponent<T>();
  }

  static void Prewarm<T>(ObjectPool<T> pool, int count) where T : class
  {
    var warm = new T[count];
    for (int i = 0; i < count; i++) warm[i] = pool.Get();
    for (int i = 0; i < count; i++) pool.Release(warm[i]);
  }
}
