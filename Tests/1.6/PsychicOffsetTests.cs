#nullable enable

using System.Reflection;
using Verse;
using Xunit;

namespace HemophageWarcasket.Tests;

// The psychic settings (Settings_Psychic, PsychicOutlook). The one thing they reach in the game by name is
// ThingDef's private cache of a def's detailed description, which lists the piece's psychic
// sensitivity offset and which a settings write clears. Without the field the settings stand
// down with a warning and the description keeps its first text, which no build fails on. The
// summary's arithmetic is what the full set leaves a pilot with: the set's total on top of
// 100% and the pilot's genes, never under 0%.
public class PsychicOffsetTests
{
    // The shipped -120%, half of it, none of it and a bonus, for a baseliner and for a
    // sanguophage, whose psy-sensitive gene adds 20%.
    [Theory]
    [InlineData(-120f, 0f, 1f, 0f)]
    [InlineData(-120f, 0.2f, 1f, 0f)]
    [InlineData(-150f, 0.2f, 1f, 0f)]
    [InlineData(-60f, 0f, 1f, 40f)]
    [InlineData(-60f, 0.2f, 1f, 60f)]
    [InlineData(0f, 0.2f, 1f, 120f)]
    [InlineData(50f, 0f, 1f, 150f)]
    [InlineData(-20f, 0.2f, 0.5f, 50f)]
    public void Net_AddsTheSetToTheGenesAndStopsAtZero(float total, float geneOffset, float geneFactor, float expected)
    {
        Assert.Equal(expected, PsychicOutlook.Net(total, geneOffset, geneFactor), 3);
    }

    [Fact]
    public void Vanilla_HasTheDescriptionCache()
    {
        FieldInfo? field = typeof(ThingDef).GetField(
            HemophageWarcasketSettings.DescriptionCacheFieldName, BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.NotNull(field);
        Assert.Equal(typeof(string), field!.FieldType);
    }
}
