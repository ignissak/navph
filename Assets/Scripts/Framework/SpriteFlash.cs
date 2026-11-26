using UnityEngine;

// White hit flash (GDD §4.1) for a sprite drawn with the SpriteFlash material. The owner
// counts the time and calls Set(true/false). The property block is only on the renderer while
// it flashes: a renderer with a block drops out of SRP batching, and with hundreds of enemies
// on screen only the few that were just hit should pay for that.
public sealed class SpriteFlash
{
  static readonly int FlashAmount = Shader.PropertyToID("_FlashAmount");

  readonly SpriteRenderer sprite;
  readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
  bool on;

  public SpriteFlash(SpriteRenderer sprite) => this.sprite = sprite;

  public void Set(bool flash)
  {
    if (sprite == null || flash == on) return;
    on = flash;
    if (!flash)
    {
      sprite.SetPropertyBlock(null);
      return;
    }
    sprite.GetPropertyBlock(block);
    block.SetFloat(FlashAmount, AccessibilitySettings.FlashStrength);
    sprite.SetPropertyBlock(block);
  }
}
