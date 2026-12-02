using Unity.Collections;

namespace DefendOrAttack.Core
{
    /// <summary>
    /// Safe string → FixedString conversion. The FixedString constructors throw when the UTF-8 encoding
    /// exceeds capacity (e.g. 16 non-Latin characters), so always truncate instead.
    /// </summary>
    public static class FixedStrings
    {
        public static FixedString32Bytes To32(string value)
        {
            var result = new FixedString32Bytes();
            if (!string.IsNullOrEmpty(value)) result.CopyFromTruncated(value);
            return result;
        }
    }
}
