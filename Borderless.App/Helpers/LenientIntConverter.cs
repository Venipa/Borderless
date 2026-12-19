using System.Text.Json;
using System.Text.Json.Serialization;

namespace Borderless.App.Helpers;

/// <summary>Reads anything that is not a whole number as 0, so one bad value can't make the whole file unreadable.</summary>
internal sealed class LenientIntConverter : JsonConverter<int>
{
    public override bool HandleNull => true;

    public override int Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out var value))
        {
            return value;
        }

        reader.Skip();
        return 0;
    }

    public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options) => writer.WriteNumberValue(value);
}
