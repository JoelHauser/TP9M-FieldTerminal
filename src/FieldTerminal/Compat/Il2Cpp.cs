// The 5.0 client is IL2CPP: its objects are wrappers around pointers, its arrays and lists are types of their own, and a
// cast goes through TryCast. The 4.1 client is ordinary .NET. These few stand-ins carry the same names, so that the
// sources of the 5.0 version compile as they are, and do the plain thing.

// Pointers only tell whether two wrappers stand for the same object. Here that is the object itself: == compares references.
global using IntPtr = System.Object;
global using IEffectsController = EffectsController;

using System.Collections;

namespace FieldTerminal.Compat
{
    /// <summary>The blur of the 5.0 client's second camera system. There is none here, so it is never found.</summary>
    internal sealed class NoBlur { public bool IsEnabled { get; set; } }

    internal static class Casts
    {
        public static T? TryCast<T>(this object? from) where T : class => from as T;
        public static T Cast<T>(this object from) where T : class => (T)from;

        extension(object from)
        {
            public IntPtr Pointer => from;
        }
    }
}

namespace Il2CppInterop.Runtime
{
    internal static class Il2CppType
    {
        public static Type Of<T>() => typeof(T);
    }
}

namespace Il2CppInterop.Runtime.InteropTypes
{
}

namespace Il2CppInterop.Runtime.InteropTypes.Arrays
{
    /// <summary>An array of the game. It is the array that was given, not a copy.</summary>
    internal readonly struct Il2CppStructArray<T>(T[] all) : IEnumerable<T> where T : struct
    {
        private readonly T[] _all = all;
        public Il2CppStructArray(long length) : this(new T[length]) { }
        public int Length => _all.Length;
        public T this[int i] { get => _all[i]; set => _all[i] = value; }
        public static implicit operator T[](Il2CppStructArray<T> from) => from._all;
        public static implicit operator Il2CppStructArray<T>(T[] from) => new(from);
        public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)_all).GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => _all.GetEnumerator();
    }
}

namespace Il2CppSystem.Collections.Generic
{
    internal sealed class List<T> : System.Collections.Generic.List<T>;
}
