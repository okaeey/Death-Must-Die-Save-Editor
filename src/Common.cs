using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Numerics;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DeathWorkshop
{
    internal static class Data
    {
        internal static readonly UTF8Encoding Utf8 = new UTF8Encoding(false,true);
        internal static void Require(bool condition,string message)
        { if (!condition) throw new InvalidDataException(message); }

        internal static JObject Object(string text)
        {
            VerifyDecimalPrecision(text);
            using (var reader = new JsonTextReader(new StringReader(text)) {
                DateParseHandling = DateParseHandling.None, FloatParseHandling = FloatParseHandling.Decimal, MaxDepth = 80 })
            {
                var result = JObject.Load(reader,new JsonLoadSettings { DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error });
                Require(!reader.Read(),"Unexpected data after JSON.");
                return result;
            }
        }
        // Json.NET can round a decimal token while parsing it. Refuse such documents before any edit.
        static void VerifyDecimalPrecision(string text)
        {
            for(int i=0;i<text.Length;i++){
                char c=text[i];
                if(c=='"'){
                    while(++i<text.Length){if(text[i]=='\\'){i++;continue;}if(text[i]=='"')break;}
                    continue;
                }
                if(c!='-' && (c<'0'||c>'9'))continue;
                int start=i;
                while(i+1<text.Length && "0123456789.+-eE".IndexOf(text[i+1])>=0)i++;
                string token=text.Substring(start,i-start+1);
                if(token.IndexOfAny(new[]{'.','e','E'})<0)continue;
                Require(decimal.TryParse(token,NumberStyles.Float,CultureInfo.InvariantCulture,out var value)
                    && CanonicalNumber(token)==CanonicalNumber(value.ToString("G29",CultureInfo.InvariantCulture)),
                    "The save contains an unrecognized precision-sensitive number. Editing is locked.");
            }
        }
        static string CanonicalNumber(string token)
        {
            string[] parts=token.ToLowerInvariant().Split('e');string mantissa=parts[0];
            var exponent=parts.Length>1?BigInteger.Parse(parts[1],CultureInfo.InvariantCulture):BigInteger.Zero;
            int point=mantissa.IndexOf('.');if(point>=0)exponent-=mantissa.Length-point-1;
            string digits=mantissa.TrimStart('-','+').Replace(".","").TrimStart('0');
            if(digits.Length==0)return "0";
            string significant=digits.TrimEnd('0');exponent+=digits.Length-significant.Length;
            return (mantissa.StartsWith("-")?"-":"")+significant+"e"+exponent.ToString(CultureInfo.InvariantCulture);
        }
        internal static JArray Array(JToken obj,string key)
        { return obj is JObject o && o[key] is JArray a ? a : throw new InvalidDataException("Missing array: "+key); }
        internal static string String(JToken obj,string key)
        { Require(obj is JObject o && o[key]?.Type==JTokenType.String,"Missing text: "+key); return (string)((JObject)obj)[key]; }
        internal static bool Flag(JToken obj,string key)
        { Require(obj is JObject o && o[key]?.Type==JTokenType.Boolean,"Missing true/false field: "+key); return (bool)((JObject)obj)[key]; }
        internal static int Integer(JToken obj,string key)
        {
            Require(obj is JObject o && o[key]?.Type==JTokenType.Integer,"Expected whole number: "+key);
            long value;
            try{value=(long)((JObject)obj)[key];}
            catch(OverflowException){throw new InvalidDataException("Whole number out of range: "+key);}
            Require(value>=int.MinValue && value<=int.MaxValue,"Whole number out of range: "+key);
            return (int)value;
        }
        internal static ulong Id(JToken obj)
        {
            Require(obj is JObject o && o["_value"]?.Type==JTokenType.Integer,"Missing inventory ID.");
            try{return checked((ulong)((JObject)obj)["_value"]);}
            catch(OverflowException){throw new InvalidDataException("Inventory ID out of range.");}
        }
        internal static JObject IdObject(ulong id) => new JObject {["_value"]=id};
        internal static string Json(JToken token) => token.ToString(Formatting.None);
        internal static JObject Copy(JObject o) => (JObject)o.DeepClone();
        internal static string Hash(byte[] b) { using(var h=SHA256.Create()) return BitConverter.ToString(h.ComputeHash(b)).Replace("-",""); }
        internal static string FileHash(string path) { using(var h=SHA256.Create()) using(var f=File.OpenRead(path)) return BitConverter.ToString(h.ComputeHash(f)).Replace("-",""); }
        internal static int Level(string s)
        {
            Require(int.TryParse(s,NumberStyles.None,CultureInfo.InvariantCulture,out int x) && x>=1,"Enter a positive whole number of affix levels.");
            return x;
        }
        internal static byte[] LimitedRead(string path,int max)
        { Require(new FileInfo(path).Length<=max,"File exceeds the supported size."); return File.ReadAllBytes(path); }
    }
}
