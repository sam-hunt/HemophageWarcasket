#nullable enable

using System.Reflection;
using Verse;
using Xunit;

namespace HemophageWarcasket.Tests;

// The one thing the psychic settings reach in the game by name (Settings_Psychic): ThingDef's
// private cache of a def's detailed description, which lists the piece's psychic sensitivity
// offset and which a settings write clears. Without the field the settings stand down with a
// warning and the description keeps its first text, which no build fails on.
public class PsychicOffsetTests
{
    [Fact]
    public void Vanilla_HasTheDescriptionCache()
    {
        FieldInfo? field = typeof(ThingDef).GetField(
            HemophageWarcasketSettings.DescriptionCacheFieldName, BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.NotNull(field);
        Assert.Equal(typeof(string), field!.FieldType);
    }
}
