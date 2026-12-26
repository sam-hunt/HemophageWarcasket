using UnityEngine;

namespace HemophageWarcasket;

// What the psychic settings' summary says the full set leaves a pilot with (Settings_Psychic).
// Pure, and outside the settings class so the tests can load it: that class holds fields of
// VEF's types, which the test host has no assembly for.
public static class PsychicOutlook
{
    // The psychic sensitivity, in percent, of a pilot in a set whose pieces' offsets sum to
    // the given total, in percent, and whose genes add the offset and multiply by the factor,
    // both as a def writes them. StatWorker sums every offset onto the stat's base of 1
    // before any factor and holds the result to the stat's minimum of 0 (GetValueUnfinalized,
    // 1.6 and 1.7).
    public static float Net(float total, float geneOffset, float geneFactor) =>
        Mathf.Max(0f, (100f + geneOffset * 100f + total) * geneFactor);
}
