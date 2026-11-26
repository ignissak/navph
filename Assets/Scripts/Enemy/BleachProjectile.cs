using UnityEngine;

// Upratovačka's bleach (GDD §3.5): thrown in an arc at where the player stood, like the
// skeleton's bone. It does not hurt by itself; where it lands it leaves a poison puddle that
// gets the shot's damage per tick.
public class BleachProjectile : LobbedProjectile
{
  [SerializeField] PoisonPuddle puddlePrefab;

  void Start() => PoisonPuddle.Prewarm(puddlePrefab);

  protected override bool Landed()
  {
    PoisonPuddle.Spawn(puddlePrefab, transform.position, Damage);
    Release();
    return true;
  }
}
