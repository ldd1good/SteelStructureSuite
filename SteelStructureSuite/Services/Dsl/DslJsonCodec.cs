using System;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
#if NET8_0_OR_GREATER
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
#endif
using SteelStructureSuite.Domain.Dsl;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>
    /// 双框架零第三方依赖 JSON 编解码器：
    /// - net8.0 / net8.0-windows 使用 System.Text.Json
    /// - net48 复用 BCL 内置 DataContractJsonSerializer（与 StructureTemplateStore / AssemblyTemplateStore 一致）
    /// </summary>
    public static class DslJsonCodec
    {
#if NET8_0_OR_GREATER
        private static readonly JsonSerializerOptions ReadOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        private static readonly JsonSerializerOptions WriteOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
#endif

        public static DslDocument DeserializeDocument(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new ArgumentException("JSON 字符串不能为空。", nameof(json));

#if NET8_0_OR_GREATER
            return JsonSerializer.Deserialize<DslDocument>(json, ReadOptions);
#else
            return DeserializeWithDataContract<DslDocument>(json);
#endif
        }

        public static string SerializeDocument(DslDocument doc)
        {
            if (doc == null) throw new ArgumentNullException(nameof(doc));
#if NET8_0_OR_GREATER
            return JsonSerializer.Serialize(doc, WriteOptions);
#else
            return SerializeWithDataContract(doc);
#endif
        }

        public static string SerializeObject<T>(T value)
        {
#if NET8_0_OR_GREATER
            return JsonSerializer.Serialize(value, WriteOptions);
#else
            return SerializeWithDataContract(value);
#endif
        }

        /// <summary>
        /// 显式 DataContractJsonSerializer 反序列化入口（net48 主路径；net8.0 单测亦可直接调用以验证双框架一致性）。
        /// </summary>
        public static T DeserializeWithDataContract<T>(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new ArgumentException("JSON 字符串不能为空。", nameof(json));

            var settings = new DataContractJsonSerializerSettings
            {
                UseSimpleDictionaryFormat = true
            };
            var serializer = new DataContractJsonSerializer(typeof(T), settings);
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            using (var ms = new MemoryStream(bytes))
            {
                return (T)serializer.ReadObject(ms);
            }
        }

        /// <summary>
        /// 显式 DataContractJsonSerializer 序列化入口（net48 主路径；net8.0 单测亦可直接调用以验证双框架一致性）。
        /// </summary>
        public static string SerializeWithDataContract<T>(T value)
        {
            var settings = new DataContractJsonSerializerSettings
            {
                UseSimpleDictionaryFormat = true
            };
            var serializer = new DataContractJsonSerializer(typeof(T), settings);
            using (var ms = new MemoryStream())
            {
                serializer.WriteObject(ms, value);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }
    }
}
