using System;
using System.Collections.Generic;

// Player-initiated combos (#33), one per active weapon slot. Plain C#: ComboController feeds
// it the equipped weapons, arrows and time, the HUD reads it.
//
// A weapon's combo is ready unless it is cooling down from its last crit; each weapon has its
// own cooldown (WeaponDataSO.comboCooldown). The player types whenever they like: the first
// arrow picks every ready weapon whose combo starts with it, each next arrow drops the ones
// it doesn't match, so at most one combo is left by the time it can finish.
// Finishing one fires that weapon's crit and starts its cooldown. An arrow none of the picked
// combos expect, or running out of InputTime, resets the input at no cost.
public class ComboTracker
{
    // Failed: wrong arrow. Expired: out of time. Dropped: another weapon's combo took over.
    public enum End { Completed, Failed, Expired, Dropped }

    class Slot
    {
        public Direction[] sequence = Array.Empty<Direction>();
        public float cooldown;
        public float cooldownTotal;
        public float cooldownRemaining;
        public bool candidate;
    }

    readonly List<Slot> slots = new List<Slot>();
    int typed;
    float inputRemaining;

    // Seconds to finish a combo after its first arrow.
    public float InputTime { get; set; } = 1.5f;

    // Slot index for each.
    public event Action<int> SequenceChanged;
    public event Action<int> Advanced;
    public event Action<int, End> Ended;

    public IReadOnlyList<Direction> Sequence(int slot) =>
        Has(slot) ? slots[slot].sequence : Array.Empty<Direction>();

    public bool IsReady(int slot) => Has(slot) && IsReady(slots[slot]);

    // Arrows of this slot's combo typed so far; 0 unless the input is still on its combo.
    public int Progress(int slot) => Has(slot) && slots[slot].candidate ? typed : 0;

    // 1 right after a crit, 0 once ready again.
    public float CooldownNormalized(int slot)
    {
        if (!Has(slot) || slots[slot].cooldownTotal <= 0f) return 0f;
        Slot s = slots[slot];
        return Math.Clamp(s.cooldownRemaining / s.cooldownTotal, 0f, 1f);
    }

    // Time left to finish the combo being typed, 1 at the first arrow.
    public float InputRemainingNormalized =>
        typed > 0 && InputTime > 0f ? Math.Clamp(inputRemaining / InputTime, 0f, 1f) : 0f;

    // The weapon in the slot changed: a new one starts ready, an empty slot has no combo.
    // `cooldown` is how long its combo is unavailable after it crits.
    public void SetSequence(int slot, Direction[] sequence, float cooldown)
    {
        if (slot < 0) return;
        while (slots.Count <= slot) slots.Add(new Slot());

        Slot s = slots[slot];
        if (s.candidate) Drop(slot);
        s.sequence = sequence ?? Array.Empty<Direction>();
        s.cooldown = Math.Max(cooldown, 0f);
        s.cooldownTotal = s.cooldownRemaining = 0f;
        SequenceChanged?.Invoke(slot);
    }

    // Drops whatever is being typed, e.g. when the controller is disabled.
    public void ResetInput()
    {
        for (int i = 0; i < slots.Count; i++)
            if (slots[i].candidate) Drop(i);
    }

    // A zero dt is the pause: cooldowns and the input time wait.
    public void Tick(float dt)
    {
        if (dt <= 0f) return;
        foreach (Slot s in slots)
            if (s.cooldownRemaining > 0f) s.cooldownRemaining -= dt;

        if (typed == 0) return;
        inputRemaining -= dt;
        if (inputRemaining <= 0f) EndInput(End.Expired);
    }

    // Returns the slot whose combo this arrow finished, or -1.
    public int Submit(Direction arrow)
    {
        if (typed == 0)
        {
            bool any = false;
            foreach (Slot s in slots)
            {
                s.candidate = IsReady(s) && s.sequence[0] == arrow;
                any |= s.candidate;
            }
            // Nothing was started, so there is nothing to miss.
            if (!any) return -1;
            inputRemaining = InputTime;
        }
        else
        {
            bool any = false;
            foreach (Slot s in slots)
                if (s.candidate && s.sequence[typed] == arrow) { any = true; break; }
            if (!any)
            {
                EndInput(End.Failed);
                return -1;
            }
            for (int i = 0; i < slots.Count; i++)
                if (slots[i].candidate && slots[i].sequence[typed] != arrow) Drop(i);
        }

        typed++;
        int winner = -1;
        for (int i = 0; i < slots.Count; i++)
            if (slots[i].candidate && slots[i].sequence.Length == typed) { winner = i; break; }

        if (winner < 0)
        {
            for (int i = 0; i < slots.Count; i++)
                if (slots[i].candidate) Advanced?.Invoke(i);
            return -1;
        }

        Slot won = slots[winner];
        won.cooldownTotal = won.cooldownRemaining = won.cooldown;
        won.candidate = false;
        Ended?.Invoke(winner, End.Completed);
        ResetInput();
        typed = 0;
        return winner;
    }

    bool Has(int slot) => slot >= 0 && slot < slots.Count;

    static bool IsReady(Slot s) => s.sequence.Length > 0 && s.cooldownRemaining <= 0f;

    void EndInput(End end)
    {
        typed = 0;
        for (int i = 0; i < slots.Count; i++)
        {
            if (!slots[i].candidate) continue;
            slots[i].candidate = false;
            Ended?.Invoke(i, end);
        }
    }

    void Drop(int slot)
    {
        slots[slot].candidate = false;
        Ended?.Invoke(slot, End.Dropped);
        bool anyLeft = false;
        foreach (Slot s in slots) anyLeft |= s.candidate;
        if (!anyLeft) typed = 0;
    }
}
