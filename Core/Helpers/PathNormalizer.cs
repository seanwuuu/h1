using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Helpers
{
    public static class PathNormalizer
    {
        /// <summary>
        /// 规范化路径分隔符（将所有分隔符统一为系统标准）
        /// </summary>
        public static string NormalizePathSeparators(string path)
        {
            if (string.IsNullOrEmpty(path))
                return path;

            // 获取当前系统的目录分隔符
            char systemSeparator = Path.DirectorySeparatorChar; // Windows: '\', Linux: '/'
            char altSeparator = Path.AltDirectorySeparatorChar; // Windows: '/', Linux: '\'

            Console.WriteLine($"系统分隔符: '{systemSeparator}'");
            Console.WriteLine($"备用分隔符: '{altSeparator}'");

            // 步骤1: 统一所有分隔符为系统标准
            string normalized = path
                .Replace(altSeparator, systemSeparator)  // 将备用分隔符转为系统分隔符
                .Replace('\\', systemSeparator)          // 确保所有反斜杠都被处理
                .Replace('/', systemSeparator);          // 确保所有正斜杠都被处理

            // 步骤2: 移除重复的分隔符
            string doubleSeparator = systemSeparator.ToString() + systemSeparator.ToString();
            while (normalized.Contains(doubleSeparator))
            {
                normalized = normalized.Replace(doubleSeparator, systemSeparator.ToString());
            }

            // 步骤3: 处理网络路径和根路径的特殊情况
            if (normalized.StartsWith($"{systemSeparator}{systemSeparator}"))
            {
                // 网络路径应该保留双斜杠开头 \\server\share
                // 这里不做处理，保持原样
            }
            else if (normalized.Length > 1 && normalized[1] == ':' && systemSeparator == '\\')
            {
                // Windows驱动器路径如 C:\folder，确保格式正确
                if (normalized.Length > 2 && normalized[2] != systemSeparator)
                {
                    normalized = normalized.Insert(2, systemSeparator.ToString());
                }
            }

            return normalized;
        }

        /// <summary>
        /// 详细版本的规范化（带日志）
        /// </summary>
        public static string NormalizePathSeparatorsDetailed(string path)
        {
            if (string.IsNullOrEmpty(path))
                return path;

            Console.WriteLine($"原始路径: {path}");

            string original = path;
            char systemSeparator = Path.DirectorySeparatorChar;

            // 记录所有修改
            var modifications = new List<string>();

            // 1. 替换备用分隔符
            if (path.Contains(Path.AltDirectorySeparatorChar))
            {
                path = path.Replace(Path.AltDirectorySeparatorChar, systemSeparator);
                modifications.Add($"替换备用分隔符为 '{systemSeparator}'");
            }

            // 2. 统一风格
            if (systemSeparator == '\\')
            {
                // Windows系统：确保使用反斜杠
                if (path.Contains('/'))
                {
                    path = path.Replace('/', '\\');
                    modifications.Add("统一为正斜杠为反斜杠");
                }
            }
            else
            {
                // Linux系统：确保使用正斜杠
                if (path.Contains('\\'))
                {
                    path = path.Replace('\\', '/');
                    modifications.Add("统一反斜杠为正斜杠");
                }
            }

            // 3. 移除重复分隔符
            string doubleSeparator = systemSeparator.ToString() + systemSeparator.ToString();
            int count = 0;
            while (path.Contains(doubleSeparator) && !IsNetworkPath(path, systemSeparator))
            {
                path = path.Replace(doubleSeparator, systemSeparator.ToString());
                count++;
            }
            if (count > 0)
            {
                modifications.Add($"移除 {count} 处重复分隔符");
            }

            // 4. 处理Windows驱动器号
            if (systemSeparator == '\\' && path.Length >= 2 && path[1] == ':')
            {
                if (path.Length == 2)
                {
                    path += '\\';
                    modifications.Add("添加根目录分隔符");
                }
                else if (path.Length > 2 && path[2] != '\\')
                {
                    path = path.Insert(2, "\\");
                    modifications.Add("修复驱动器号后的分隔符");
                }
            }

            Console.WriteLine($"规范化后: {path}");
            if (modifications.Any())
            {
                Console.WriteLine($"修改: {string.Join(", ", modifications)}");
            }

            return path;
        }

        /// <summary>
        /// 判断是否为网络路径
        /// </summary>
        private static bool IsNetworkPath(string path, char separator)
        {
            return path.StartsWith($"{separator}{separator}") &&
                   !path.StartsWith($"{separator}{separator}?\\") && // 不是长路径前缀
                   path.Length > 2 && path[2] != '?'; // 不是UNC路径
        }

        /// <summary>
        /// 转换为正斜杠格式（跨平台友好）
        /// </summary>
        public static string ToForwardSlashes(string path)
        {
            return path?.Replace('\\', '/');
        }

        /// <summary>
        /// 转换为反斜杠格式（Windows风格）
        /// </summary>
        public static string ToBackSlashes(string path)
        {
            return path?.Replace('/', '\\');
        }

        /// <summary>
        /// 获取适合显示的路径
        /// </summary>
        public static string GetDisplayPath(string path)
        {
            if (string.IsNullOrEmpty(path))
                return path;

            // 使用正斜杠显示，看起来更清爽
            return ToForwardSlashes(path);
        }
    }
}
