using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace HemophageWarcasket;

// Psychic section: what each piece of the set does to its wearer's psychic sensitivity, one
// slider a piece, stored and shown in percent and written onto the PsychicSensitivity entry of
// that piece def's equippedStatOffsets. The defs' values are the defaults, and their headers
// say why the three of them leave a sanguophage psychically deaf. Every row runs as far above
// zero as below it, from a piece that deafens a baseliner alone to one that doubles their
// sensitivity, so a player can drop the deafness or turn it into a bonus. The summary gives
// the three rows' sum, the full set's, signed as an offset, and what it leaves a baseliner
// and a sanguophage with: a bare percentage after "by" reads as a multiplier, and the two
// results are what the player is choosing. The sanguophage's is worked from the offsets and
// factors of the genes Biotech's xenotype def lists, read when the defaults are, so it
// follows whatever the loaded mods make of that xenotype; it is a figure for the summary,
// and no mechanic reads the xenotype. The header's icon follows the sum, as what the full
// set leaves a baseliner's 100% at, on the four genes of Biotech's psychic ability spectrum,
// the only psychic sensitivity levels vanilla draws (its traits carry no icon): the
// psychically deaf gene's at 0% or under, the psychically dull gene's short of 100%, the
// psy-sensitive gene's from there up, the one the sanguophage carries, and the super
// psy-sensitive gene's from the 140% that gene gives a baseliner. Each is read off its gene
// def at draw time: a vanilla texture, which a play-data reload leaves alone, on a def that
// reload replaces.
//
// The section needs the three piece defs alone, so it stands while the abilities' defs are
// missing. A piece whose entry another mod's patch has removed has no field to write: its row
// is left out of the window, with one warning in the log, and with no row left the section is
// not drawn. The entries are found by every load, since a play-data reload replaces the defs.
// A row at its default writes the number that was read, not one that went through the
// slider's percent, so an untouched row leaves its def exactly as loaded.
//
// What a write reaches (decompile-verified on 1.6 and on 1.7.5041):
//   - StatWorker.StatOffsetFromGear reads the worn piece's def list on every call, so the
//     pilot's stat follows the write at once. Pawn_PsychicEntropyTracker keeps the stat for
//     the tick it was asked in, so psycasts and meditation follow on the next tick, which a
//     paused game waits for.
//   - ThingDef.DescriptionDetailed lists each equippedStatOffsets value of an apparel def and
//     keeps the text in the private descriptionDetailedCached, which nothing clears. It is
//     the piece's description in trade, transfer and quest tooltips, so the write clears it
//     by reflection (PsychicOffsetTests holds the field's name to the 1.6 assembly).
//   - A zero offset is still listed on the piece's info card and in its description, as +0%.
//     The entry stays in the list: it is the field its row writes.
public partial class HemophageWarcasketSettings
{
    private const string PsychicDeafGeneDefName = "PsychicAbility_Deaf";
    private const string PsychicDullGeneDefName = "PsychicAbility_Dull";
    private const string PsychicSensitiveGeneDefName = "PsychicAbility_Enhanced";
    private const string PsychicSuperSensitiveGeneDefName = "PsychicAbility_Extreme";

    // The super psy-sensitive gene's own offset, in percent: the total its icon starts at.
    private const float PsychicSuperSensitiveTotal = 40f;

    // ThingDef's private cache of DescriptionDetailed, a string.
    public const string DescriptionCacheFieldName = "descriptionDetailedCached";

    // Steps of 5, which every shipped offset is a stop of.
    private const float PsychicRange = 100f;
    private const float PsychicStep = 5f;

    public readonly Tunable psychicArmor = PsychicSlider("PsychicArmor");
    public readonly Tunable psychicShoulders = PsychicSlider("PsychicShoulders");
    public readonly Tunable psychicHelmet = PsychicSlider("PsychicHelmet");

    private PsychicPiece[] psychicPieces;

    // What the sanguophage xenotype's genes add to PsychicSensitivity and multiply it by.
    private float sanguophagePsychicOffset;
    private float sanguophagePsychicFactor = 1f;

    private static bool psychicWarned;
    private static bool descriptionCacheSought;
    private static FieldInfo descriptionCache;

    private static Tunable PsychicSlider(string key) =>
        new(key, -PsychicRange, PsychicRange, PsychicStep, SignedPercent);

    // An offset in percent with its sign, and none on zero: "+25%", "-50%", "0%".
    private static string SignedPercent(float v) => Mathf.RoundToInt(v).ToStringWithSign() + "%";

    // One piece's row and the field it writes: the def, its PsychicSensitivity entry, null
    // while the def or the entry is missing, and the value that entry held as loaded.
    private sealed class PsychicPiece(Tunable slider, string defName, string name)
    {
        public readonly Tunable slider = slider;
        public readonly string name = name;
        private ThingDef def;
        private StatModifier offset;
        private float asLoaded;

        public bool Found => offset != null;

        public void Load()
        {
            def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            offset = def?.equippedStatOffsets?.Find(m => m.stat == StatDefOf.PsychicSensitivity);
            if (offset != null)
                slider.DefaultValue = (asLoaded = offset.value) * PercentScale;
        }

        public void Apply()
        {
            if (offset == null)
                return;
            offset.value = slider.Value == slider.DefaultValue ? asLoaded : slider.Value / PercentScale;
            ClearDescriptionCache(def);
        }
    }

    private void ExposePsychicSettings()
    {
        psychicArmor.ExposeData();
        psychicShoulders.ExposeData();
        psychicHelmet.ExposeData();
    }

    private void LoadPsychicDefaults()
    {
        psychicPieces ??=
        [
            new PsychicPiece(psychicArmor, ArmorDefName, "the armor"),
            new PsychicPiece(psychicShoulders, PadsDefName, "the shoulders"),
            new PsychicPiece(psychicHelmet, HelmetDefName, "the helmet"),
        ];
        sanguophagePsychicOffset = 0f;
        sanguophagePsychicFactor = 1f;
        foreach (GeneDef gene in XenotypeDefOf.Sanguophage?.genes ?? [])
        {
            sanguophagePsychicOffset += gene.statOffsets.GetStatOffsetFromList(StatDefOf.PsychicSensitivity);
            sanguophagePsychicFactor *= gene.statFactors.GetStatFactorFromList(StatDefOf.PsychicSensitivity);
        }
        string missing = null;
        foreach (PsychicPiece piece in psychicPieces)
        {
            piece.Load();
            if (!piece.Found)
                missing = missing == null ? piece.name : missing + ", " + piece.name;
        }
        if (missing == null || psychicWarned)
            return;
        psychicWarned = true;
        Log.Warning("[Hemophage Warcasket] Settings found no PsychicSensitivity offset on " + missing
            + ". Another mod's patch has probably removed it, and its row is left out of the settings window.");
    }

    // Nothing before the defaults are read.
    private void ApplyPsychicToDefs()
    {
        if (psychicPieces == null)
            return;
        foreach (PsychicPiece piece in psychicPieces)
            piece.Apply();
    }

    private void ResetPsychicSettings()
    {
        psychicArmor.Reset();
        psychicShoulders.Reset();
        psychicHelmet.Reset();
    }

    private void DrawPsychicSection(Listing_Standard listing)
    {
        if (psychicPieces == null || !Array.Exists(psychicPieces, piece => piece.Found))
            return;
        SectionHeader(listing, "HPWC_SectionPsychic", PsychicIcon(PsychicTotal()),
            HeaderTip("HPWC_SectionPsychic".Translate(), "HPWC_SectionPsychicDesc".Translate()));
        SummaryRow(listing, PsychicSummary);
        foreach (PsychicPiece piece in psychicPieces)
        {
            if (piece.Found)
                piece.slider.DoRow(listing);
        }
    }

    // The sum of the pieces' offsets, the full set's, in whole percent.
    private int PsychicTotal()
    {
        float sum = 0f;
        foreach (PsychicPiece piece in psychicPieces)
        {
            if (piece.Found)
                sum += piece.slider.Value;
        }
        return Mathf.RoundToInt(sum);
    }

    // The header's icon for a total, by what it leaves of a baseliner's 100%.
    private static Texture2D PsychicIcon(int total)
    {
        string gene = total <= -PercentScale ? PsychicDeafGeneDefName
            : total < 0 ? PsychicDullGeneDefName
            : total < PsychicSuperSensitiveTotal ? PsychicSensitiveGeneDefName
            : PsychicSuperSensitiveGeneDefName;
        return DefDatabase<GeneDef>.GetNamedSilentFail(gene)?.Icon;
    }

    // What the section's rows amount to: the full set's total and the sensitivity it leaves a
    // baseliner and a sanguophage. One key for a total and one for none, which names no
    // offset.
    private string PsychicSummary()
    {
        int total = PsychicTotal();
        string baseliner = Percent(PsychicOutlook.Net(total, 0f, 1f));
        string sanguophage = Percent(PsychicOutlook.Net(total, sanguophagePsychicOffset, sanguophagePsychicFactor));
        return (total == 0 ? "HPWC_PsychicSummaryNone" : "HPWC_PsychicSummary")
            .Translate(SignedPercent(total), baseliner, sanguophage);
    }

    private static void ClearDescriptionCache(ThingDef def)
    {
        if (!descriptionCacheSought)
        {
            descriptionCacheSought = true;
            descriptionCache = AccessTools.Field(typeof(ThingDef), DescriptionCacheFieldName);
            if (descriptionCache == null)
            {
                Log.Warning("[Hemophage Warcasket] ThingDef." + DescriptionCacheFieldName + " was not found, so a piece's description "
                    + "will keep the psychic sensitivity it was first shown with until the game is restarted.");
            }
        }
        descriptionCache?.SetValue(def, null);
    }
}
