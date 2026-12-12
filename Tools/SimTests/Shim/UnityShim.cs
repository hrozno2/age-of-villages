// Stand-ins for the little of Unity the simulation tests touch, so they run under plain .NET.
using System;
using System.IO;
using System.Reflection;
using System.Text.Json;
using NUnit.Framework;

namespace UnityEngine
{
    public static class JsonUtility
    {
        static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            IncludeFields = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };

        public static T FromJson<T>(string json)
        {
            var value = JsonSerializer.Deserialize<T>(json, Options);
            return (T)FillNulls(value, typeof(T));
        }

        // Unity's JsonUtility never leaves a serializable field null: strings come back empty, arrays empty,
        // nested serializable classes constructed. Match that so the two runners agree.
        static object FillNulls(object value, Type type)
        {
            if (type == typeof(string)) return value ?? "";
            if (type.IsArray)
            {
                var elem = type.GetElementType();
                var arr = (Array)value ?? Array.CreateInstance(elem, 0);
                if (!elem.IsPrimitive && !elem.IsEnum)
                    for (int i = 0; i < arr.Length; i++) arr.SetValue(FillNulls(arr.GetValue(i), elem), i);
                return arr;
            }
            if (type.IsPrimitive || type.IsEnum) return value;
            if (type.IsClass || (type.IsValueType && !type.IsPrimitive))
            {
                if (value == null)
                {
                    if (type.GetConstructor(Type.EmptyTypes) == null) return null;
                    value = Activator.CreateInstance(type);
                }
                foreach (var f in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (f.IsInitOnly) continue;
                    f.SetValue(value, FillNulls(f.GetValue(value), f.FieldType));
                }
            }
            return value;
        }
    }
}

// The tests read defs.json by a path relative to the project root, which is Unity's working directory.
[SetUpFixture]
public class RunFromProjectRoot
{
    [OneTimeSetUp]
    public void SetWorkingDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Assets", "Game"))) dir = dir.Parent;
        if (dir == null) throw new InvalidOperationException("Could not find the project root from " + AppContext.BaseDirectory);
        Environment.CurrentDirectory = dir.FullName;
    }
}
