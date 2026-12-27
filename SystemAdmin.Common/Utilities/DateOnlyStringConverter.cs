using System.Text.Json;
using System.Text.Json.Serialization;

namespace SystemAdmin.Model.ModelHelper.ModelConverter
{
    /// <summary>
    /// 将日期时间转换为 yyyy-MM-dd 格式
    /// </summary>
    public class DateOnlyStringConverter : JsonConverter<DateTime>
    {
        private const string Format = "yyyy-MM-dd";

        public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            return DateTime.Parse(reader.GetString()!);
        }

        public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(value.ToString(Format));
        }
    }
}
