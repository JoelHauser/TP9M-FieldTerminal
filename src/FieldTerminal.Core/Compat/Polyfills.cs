// What .NET 10 has and the older runtime of the SPT 4.1 client (Mono, .NET Framework 4.7.2) does not. With this the
// sources of the 5.0 version compile as they are. The plugin and the tests compile this same file in, so everything in it
// is internal. For .NET 10 it is empty.
#if NETFRAMEWORK
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;

namespace System.Runtime.CompilerServices
{
    // The compiler looks these up by name: init, required and the rest are only marks in the file.
    internal static class IsExternalInit;

    [AttributeUsage(AttributeTargets.All, Inherited = false)]
    internal sealed class RequiredMemberAttribute : Attribute;

    [AttributeUsage(AttributeTargets.All, AllowMultiple = true, Inherited = false)]
    internal sealed class CompilerFeatureRequiredAttribute(string featureName) : Attribute
    {
        public string FeatureName => featureName;
        public bool IsOptional { get; init; }
    }
}

namespace System.Diagnostics.CodeAnalysis
{
    [AttributeUsage(AttributeTargets.Constructor, Inherited = false)]
    internal sealed class SetsRequiredMembersAttribute : Attribute;

    [AttributeUsage(AttributeTargets.Parameter)]
    internal sealed class NotNullWhenAttribute(bool returnValue) : Attribute { public bool ReturnValue => returnValue; }
}

namespace System
{
    /// <summary>Only for telling two sets of settings apart.</summary>
    internal static class HashCode
    {
        public static int Combine(params object?[] all)
        {
            int sum = 17;
            foreach (object? one in all) sum = unchecked(sum * 31 + (one?.GetHashCode() ?? 0));
            return sum;
        }
    }

    /// <summary>For places counted from the end, such as [^1].</summary>
    internal readonly struct Index(int value, bool fromEnd = false)
    {
        public static implicit operator Index(int value) => new(value);
        public int GetOffset(int length) => fromEnd ? length - value : value;
    }

    internal readonly struct Range(Index start, Index end)
    {
        public Index Start => start;
        public Index End => end;
        public static Range StartAt(Index start) => new(start, new Index(0, true));
        public static Range EndAt(Index end) => new(new Index(0), end);
    }

    /// <summary>Mathematics in float. The numbers are the same: .NET 10 rounds the exact result too, this one rounds twice.</summary>
    internal static class MathF
    {
        public const float PI = 3.14159265f;
        public static float Abs(float x) => Math.Abs(x);
        public static float Min(float a, float b) => Math.Min(a, b);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static float Sqrt(float x) => (float)Math.Sqrt(x);
        public static float Sin(float x) => (float)Math.Sin(x);
        public static float Cos(float x) => (float)Math.Cos(x);
        public static float Tan(float x) => (float)Math.Tan(x);
        public static float Acos(float x) => (float)Math.Acos(x);
        public static float Atan(float x) => (float)Math.Atan(x);
        public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
        public static float Tanh(float x) => (float)Math.Tanh(x);
        public static int Sign(float x) => Math.Sign(x);
        public static float Exp(float x) => (float)Math.Exp(x);
        public static float Log(float x) => (float)Math.Log(x);
        public static float Pow(float x, float y) => (float)Math.Pow(x, y);
        public static float Cbrt(float x) => (float)(x < 0f ? -Math.Pow(-(double)x, 1.0 / 3.0) : Math.Pow(x, 1.0 / 3.0));
        public static float Floor(float x) => (float)Math.Floor(x);
        public static float Ceiling(float x) => (float)Math.Ceiling(x);
        public static float Round(float x) => (float)Math.Round(x);
        public static float Round(float x, int digits) => (float)Math.Round(x, digits);
        public static float Truncate(float x) => (float)Math.Truncate(x);
    }
}

namespace System.Collections.Generic
{
    /// <summary>The same object, whatever it says about itself.</summary>
    internal sealed class ReferenceEqualityComparer : IEqualityComparer<object?>
    {
        public static ReferenceEqualityComparer Instance { get; } = new();
        bool IEqualityComparer<object?>.Equals(object? a, object? b) => ReferenceEquals(a, b);
        int IEqualityComparer<object?>.GetHashCode(object? o) => RuntimeHelpers.GetHashCode(o);
    }
}

namespace FieldTerminal.Compat
{
    /// <summary>Newer functions of the types that this runtime has. Seen everywhere, because the project uses this namespace globally.</summary>
    internal static class Newer
    {
        extension(Math)
        {
            public static float Clamp(float value, float min, float max) => value < min ? min : value > max ? max : value;
            public static double Clamp(double value, double min, double max) => value < min ? min : value > max ? max : value;
            public static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;
        }

        extension(Enum)
        {
            public static T[] GetValues<T>() where T : struct, Enum => (T[])Enum.GetValues(typeof(T));

            public static bool TryParse(Type type, string text, bool ignoreCase, out object? value)
            {
                try { value = Enum.Parse(type, text, ignoreCase); return true; }
                catch (ArgumentException) { value = null; return false; }
            }
        }

        /// <summary>Below 1, also after rounding.</summary>
        public static float NextSingle(this Random random) => Math.Min((float)random.NextDouble(), 0.99999994f);

        public static bool Contains(this string text, char c) => text.IndexOf(c) >= 0;
        public static bool Contains(this string text, string part, StringComparison how) => text.IndexOf(part, how) >= 0;
        public static bool StartsWith(this string text, char c) => text.Length > 0 && text[0] == c;
        public static bool EndsWith(this string text, char c) => text.Length > 0 && text[^1] == c;

        public static TValue? GetValueOrDefault<TKey, TValue>(this Dictionary<TKey, TValue> all, TKey key) => all.TryGetValue(key, out TValue? value) ? value : default;
        public static TValue GetValueOrDefault<TKey, TValue>(this Dictionary<TKey, TValue> all, TKey key, TValue other) => all.TryGetValue(key, out TValue? value) ? value : other;

        public static bool TryAdd<TKey, TValue>(this Dictionary<TKey, TValue> all, TKey key, TValue value)
        {
            if (all.ContainsKey(key)) return false;
            all.Add(key, value);
            return true;
        }

        public static void Deconstruct<TKey, TValue>(this KeyValuePair<TKey, TValue> pair, out TKey key, out TValue value) => (key, value) = (pair.Key, pair.Value);

        /// <summary>The first of the largest ones, as in .NET 10. Null when there is none.</summary>
        public static T? MaxBy<T, TKey>(this IEnumerable<T> all, Func<T, TKey> by)
        {
            T? most = default;
            TKey? key = default;
            bool any = false;
            foreach (T one in all)
            {
                TKey its = by(one);
                if (any && Comparer<TKey>.Default.Compare(its, key!) <= 0) continue;
                (most, key, any) = (one, its, true);
            }
            return most;
        }

        public static bool TryDequeue<T>(this Queue<T> queue, out T? next)
        {
            bool any = queue.Count > 0;
            next = any ? queue.Dequeue() : default;
            return any;
        }

        public static T FirstOrDefault<T>(this IEnumerable<T> all, T other)
        {
            foreach (T one in all) return one;
            return other;
        }

        public static T FirstOrDefault<T>(this IEnumerable<T> all, Func<T, bool> fits, T other)
        {
            foreach (T one in all) if (fits(one)) return one;
            return other;
        }

        public static void ReadExactly(this Stream stream, byte[] into)
        {
            for (int at = 0; at < into.Length;)
            {
                int got = stream.Read(into, at, into.Length - at);
                if (got <= 0) throw new EndOfStreamException();
                at += got;
            }
        }
    }
}
#endif
