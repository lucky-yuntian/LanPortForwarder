using System;
using System.Collections.Generic;
using System.Linq;

namespace LanPortForwarder.Tests
{
    internal static class Assert
    {
        public static void True(bool condition)
        {
            if (!condition)
            {
                throw new InvalidOperationException("断言失败：预期为 true。");
            }
        }

        public static void False(bool condition)
        {
            if (condition)
            {
                throw new InvalidOperationException("断言失败：预期为 false。");
            }
        }

        public static void Null(object value)
        {
            if (value != null)
            {
                throw new InvalidOperationException("断言失败：预期为 null。");
            }
        }

        public static void Same(object expected, object actual)
        {
            if (!ReferenceEquals(expected, actual))
            {
                throw new InvalidOperationException("断言失败：不是同一对象实例。");
            }
        }

        public static void Equal<T>(T expected, T actual)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new InvalidOperationException("断言失败：期望值为“" + expected + "”，实际值为“" + actual + "”。");
            }
        }

        public static void Equal(byte[] expected, byte[] actual)
        {
            if (expected == null || actual == null || !expected.SequenceEqual(actual))
            {
                throw new InvalidOperationException("断言失败：字节数组不一致。");
            }
        }

        public static void Single<T>(IEnumerable<T> values)
        {
            if (values == null || values.Count() != 1)
            {
                throw new InvalidOperationException("断言失败：集合元素数量不是 1。");
            }
        }

        public static void Contains(string expectedSubstring, string actual)
        {
            if (actual == null || actual.IndexOf(expectedSubstring, StringComparison.Ordinal) < 0)
            {
                throw new InvalidOperationException("断言失败：未找到预期文本“" + expectedSubstring + "”。");
            }
        }
    }
}
