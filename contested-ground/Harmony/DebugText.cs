using System.Text;

namespace ContestedGround
{
    /// <summary>
    /// The text of an <see cref="NpcDebug.Log(Entity, DebugText)"/> line. The compiler builds an
    /// interpolated string passed there through this, so with the diagnostics off nothing in the
    /// braces runs.
    /// </summary>
    [System.Runtime.CompilerServices.InterpolatedStringHandler]
    internal readonly ref struct DebugText
    {
        private readonly StringBuilder text;

        public DebugText(int literalLength, int formattedCount, out bool wanted)
        {
            wanted = NpcDebug.On;
            text = wanted ? new StringBuilder(literalLength + formattedCount * 12) : null;
        }

        public void AppendLiteral(string value) => text.Append(value);

        public void AppendFormatted<T>(T value) => text.Append(value);

        public void AppendFormatted<T>(T value, string format) => text.Append(value is System.IFormattable formattable ? formattable.ToString(format, null) : value?.ToString());

        public override string ToString() => text?.ToString() ?? "";
    }
}

namespace System.Runtime.CompilerServices
{
    // The compiler looks for this by name; the game's runtime is older than it.
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
    internal sealed class InterpolatedStringHandlerAttribute : Attribute
    {
    }
}
