using System.Text.Json;
using System.Text.Json.Serialization;

namespace GW2EIJSON;
public sealed class PositiveZeroDoubleConverter : JsonConverter<double>
{
    public override double Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => reader.GetDouble();

    public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
    {
        double normalized = value == 0.0 ? 0.0 : value;
        writer.WriteNumberValue(normalized);
    }
}
