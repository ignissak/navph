using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Scene helper for PassiveItemsTest: keys to take or upgrade the new passives, scatter XP gems
// to see the magnet, and a small overlay with the numbers they change. Not part of the game.
public class PassiveTestControls : MonoBehaviour
{
  [SerializeField] PlayerInventory inventory;
  [SerializeField] PlayerStats stats;
  [SerializeField] PlayerMovement movement;
  [SerializeField] EnemyManager enemies;
  [SerializeField] WeaponDataSO startWeapon;
  [SerializeField] PassiveItemSO magnet;
  [SerializeField] PassiveItemSO platformShoes;
  [SerializeField] PassiveItemSO energyDrink;

  LineRenderer ring;
  float shownRadius = -1f;
  bool visible = true;
  string overlayText = "";
  float nextOverlay;

  void Start()
  {
    if (inventory != null && startWeapon != null) inventory.Equip(startWeapon);
    if (enemies != null && stats != null) enemies.SetPlayer(stats.transform);
    BuildRing();
  }

  void Update()
  {
    var kb = Keyboard.current;
    if (kb == null) return;

    if (kb.digit1Key.wasPressedThisFrame) Take(magnet);
    if (kb.digit2Key.wasPressedThisFrame) Take(platformShoes);
    if (kb.digit3Key.wasPressedThisFrame) Take(energyDrink);
    if (kb.gKey.wasPressedThisFrame) ScatterGems();
    if (kb.rKey.wasPressedThisFrame) SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex >= 0
      ? SceneManager.GetActiveScene().buildIndex : 0);
    if (kb.f2Key.wasPressedThisFrame) visible = !visible;

    DrawRing();
  }

  // First press takes the item, later presses upgrade it until its maximum.
  void Take(PassiveItemSO item)
  {
    if (inventory == null || item == null) return;
    if (!inventory.Has(item)) inventory.Equip(item);
    else inventory.Upgrade(item);
  }

  // Gems on rings around the player: the ones inside the magnet radius fly in, the rest wait.
  void ScatterGems()
  {
    if (enemies == null || stats == null) return;
    Vector2 center = stats.transform.position;
    for (int ring = 1; ring <= 4; ring++)
      for (int i = 0; i < 12; i++)
      {
        float angle = (i / 12f) * Mathf.PI * 2f;
        enemies.DropGem(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (ring * 1.5f + 0.5f), 1f);
      }
  }

  void BuildRing()
  {
    var go = new GameObject("Magnet radius");
    go.transform.SetParent(stats != null ? stats.transform : transform, false);
    ring = go.AddComponent<LineRenderer>();
    ring.useWorldSpace = false;
    ring.loop = true;
    ring.positionCount = 64;
    ring.widthMultiplier = 0.04f;
    ring.material = new Material(Shader.Find("Sprites/Default"));
    ring.startColor = ring.endColor = new Color32(0x19, 0xD3, 0xF3, 0xB0);   // cyan: XP (GDD 5.3)
    ring.sortingOrder = 20;
  }

  void DrawRing()
  {
    if (ring == null || stats == null) return;
    float r = stats.MagnetRadius;
    if (Mathf.Approximately(r, shownRadius)) return;
    shownRadius = r;
    for (int i = 0; i < ring.positionCount; i++)
    {
      float a = i / (float)ring.positionCount * Mathf.PI * 2f;
      ring.SetPosition(i, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
    }
  }

  string Level(PassiveItemSO item) =>
    item != null && inventory.Has(item) ? $"L{inventory.LevelOf(item)}/{item.MaxLevel}" : "-";

  void OnGUI()
  {
    if (!visible || inventory == null || stats == null) return;
    if (Time.unscaledTime >= nextOverlay)
    {
      nextOverlay = Time.unscaledTime + 0.25f;
      Weapon w = inventory.GetWeapon(0);
      float interval = w != null ? w.CurrentStats.interval : 0f;
      overlayText =
        "1 = Magnet   2 = Platform shoes   3 = Energy drink   (press again to upgrade)   G = scatter gems   R = reset   F2 = hide\n" +
        $"Magnet {Level(magnet)}   Platform shoes {Level(platformShoes)}   Energy drink {Level(energyDrink)}\n" +
        $"Magnet radius {stats.MagnetRadius:0.00} units   gems on the floor {enemies.GemCount}\n" +
        $"Speed {(movement != null ? movement.SpeedMultiplier * 100f : 0f):0} px/s\n" +
        $"CD interval {interval:0.00} s   XP {stats.CurrentXp:0.#}/{stats.XpToNextLevel}  level {stats.Level}";
    }
    GUI.Label(new Rect(12f, 12f, 1000f, 130f), overlayText);
  }
}
