using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CashEngine.Save
{
    /// <summary>
    /// Preserves object dictionaries with strongly typed values during JSON round-trips.
    /// </summary>
    internal sealed class JsonObjectConverter : JsonConverter<object>
    {
        public override object Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null)
            {
                return null!;
            }

            if (reader.TokenType == JsonTokenType.True || reader.TokenType == JsonTokenType.False)
            {
                return reader.GetBoolean();
            }

            if (reader.TokenType == JsonTokenType.Number)
            {
                if (reader.TryGetDecimal(out decimal decimalValue))
                {
                    return decimalValue;
                }

                if (reader.TryGetInt64(out long longValue))
                {
                    return longValue;
                }

                return reader.GetDouble();
            }

            if (reader.TokenType == JsonTokenType.String)
            {
                return reader.GetString() ?? string.Empty;
            }

            if (reader.TokenType == JsonTokenType.StartArray)
            {
                List<object> values = new List<object>();
                while (reader.Read())
                {
                    if (reader.TokenType == JsonTokenType.EndArray)
                    {
                        break;
                    }

                    values.Add(Read(ref reader, typeof(object), options));
                }

                return values;
            }

            if (reader.TokenType == JsonTokenType.StartObject)
            {
                Dictionary<string, object> values = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                while (reader.Read())
                {
                    if (reader.TokenType == JsonTokenType.EndObject)
                    {
                        break;
                    }

                    if (reader.TokenType != JsonTokenType.PropertyName)
                    {
                        throw new JsonException("Expected a property name.");
                    }

                    string propertyName = reader.GetString() ?? string.Empty;
                    reader.Read();
                    values[propertyName] = Read(ref reader, typeof(object), options);
                }

                return values;
            }

            throw new JsonException($"Unexpected token: {reader.TokenType}");
        }

        public override void Write(Utf8JsonWriter writer, object value, JsonSerializerOptions options)
        {
            if (value is null)
            {
                writer.WriteNullValue();
                return;
            }

            switch (value)
            {
                case string stringValue:
                    writer.WriteStringValue(stringValue);
                    break;
                case bool boolValue:
                    writer.WriteBooleanValue(boolValue);
                    break;
                case decimal decimalValue:
                    writer.WriteNumberValue(decimalValue);
                    break;
                case int intValue:
                    writer.WriteNumberValue(intValue);
                    break;
                case long longValue:
                    writer.WriteNumberValue(longValue);
                    break;
                case double doubleValue:
                    writer.WriteNumberValue(doubleValue);
                    break;
                case float floatValue:
                    writer.WriteNumberValue(floatValue);
                    break;
                case IEnumerable<object> enumerable:
                    writer.WriteStartArray();
                    foreach (object item in enumerable)
                    {
                        Write(writer, item, options);
                    }
                    writer.WriteEndArray();
                    break;
                case IDictionary<string, object> dictionary:
                    writer.WriteStartObject();
                    foreach (KeyValuePair<string, object> entry in dictionary)
                    {
                        writer.WritePropertyName(entry.Key);
                        Write(writer, entry.Value, options);
                    }
                    writer.WriteEndObject();
                    break;
                default:
                    JsonSerializer.Serialize(writer, value, value.GetType(), options);
                    break;
            }
        }
    }
}
