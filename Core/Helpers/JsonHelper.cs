using Logger;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using System.Xml;
using Formatting = Newtonsoft.Json.Formatting;

namespace Core.Helpers
{
    /// <summary>
    /// JSON文件读写帮助类
    /// </summary>
    public static class JsonHelper
    {/// <summary>
     /// 读本地JSON
     /// </summary>

        public static T Load<T>(string json)
        {
            if (!File.Exists(json))
            {
                return default(T);
            }
            string content = File.ReadAllText(json);
            var result = Deserialize<T>(content);
            return result;
        }

        public static T Deserialize<T>(string json)
        {
            return JsonConvert.DeserializeObject<T>(json);
        }

     
        public static void Write(object obj, string fullname, bool indented = false)
        {
            string json = Serialize(obj, indented);
            File.WriteAllText(fullname,json);
        }
        public static string Serialize(object obj, bool indented = false)
        {
            Formatting f = indented ? Formatting.Indented : Formatting.None;
            return JsonConvert.SerializeObject(obj, f);
        }
    }
}

