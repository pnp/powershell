using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PnP.PowerShell.Commands.Utilities.JSON
{
    /// <summary>
    /// Converts an enum value returned by Microsoft Graph without failing deserialization of the whole object when the value is null or not known.
    /// A null or empty value becomes the default value of the enum. An unknown value becomes its UnknownFutureValue member, or the default value if it has none.
    /// </summary>
    /// <typeparam name="T">Type of the enum</typeparam>
    internal class TolerantEnumConverter<T> : JsonConverter<T> where T : struct, Enum
    {
        private static readonly T UnknownValue = Enum.TryParse<T>("UnknownFutureValue", true, out var unknown) ? unknown : default;

        public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null)
            {
                return default;
            }

            if (reader.TokenType == JsonTokenType.Number)
            {
                return reader.TryGetInt32(out var number) && Enum.IsDefined(typeof(T), number) ? (T)Enum.ToObject(typeof(T), number) : UnknownValue;
            }

            var value = reader.GetString();
            if (string.IsNullOrWhiteSpace(value))
            {
                return default;
            }

            return Enum.TryParse<T>(value, true, out var result) && Enum.IsDefined(result) ? result : UnknownValue;
        }

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(value.ToString());
        }
    }
}
