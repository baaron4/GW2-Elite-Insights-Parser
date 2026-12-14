using System.Text.Json;
using System.Text.Json.Serialization;

namespace GW2EIJSON;

public sealed class PositiveZeroDoubleConverter : JsonConverter<double>
{
    public override double Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => reader.GetDouble();

    public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
    {
#if !DEBUG
        if (double.IsNaN(value))
        {
            writer.WriteStringValue("NaN");
            return;
        }

        if (double.IsPositiveInfinity(value))
        {
            writer.WriteStringValue("Infinity");
            return;
        }

        if (double.IsNegativeInfinity(value))
        {
            writer.WriteStringValue("-Infinity");
            return;
        }
#endif
        double normalized = value == 0.0 ? 0.0 : value;
        writer.WriteNumberValue(normalized);
    }
}
public sealed class PositiveZeroFloatConverter : JsonConverter<float>
{
    public override float Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => reader.GetSingle();

    public override void Write(Utf8JsonWriter writer, float value, JsonSerializerOptions options)
    {
#if !DEBUG
        if (float.IsNaN(value))
        {
            writer.WriteStringValue("NaN");
            return;
        }

        if (float.IsPositiveInfinity(value))
        {
            writer.WriteStringValue("Infinity");
            return;
        }

        if (float.IsNegativeInfinity(value))
        {
            writer.WriteStringValue("-Infinity");
            return;
        }
#endif
        float normalized = value == 0.0f ? 0.0f : value;
        writer.WriteNumberValue(normalized);
    }
}
