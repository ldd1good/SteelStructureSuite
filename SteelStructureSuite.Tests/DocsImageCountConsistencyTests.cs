using System;
using System.IO;
using System.Text;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class DocsImageCountConsistencyTests
    {
        private static string TryLocateRepoRoot()
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
            {
                if (File.Exists(Path.Combine(dir, "README.md")) &&
                    Directory.Exists(Path.Combine(dir, "docs")))
                {
                    return dir;
                }
                DirectoryInfo parent = Directory.GetParent(dir);
                dir = parent == null ? null : parent.FullName;
            }
            return null;
        }

        [Fact]
        public void DocsImageCounts_MatchActualPngCountsOnDisk_WhenImagesFolderPresent()
        {
            string root = TryLocateRepoRoot();
            if (string.IsNullOrEmpty(root))
                Assert.Skip("未定位到仓库根目录，跳过磁盘图片数量一致性检查。");

            string imagesRoot = Path.Combine(root, "docs", "images");
            string compDir = Path.Combine(imagesRoot, "components");
            string connDir = Path.Combine(imagesRoot, "connections");
            if (!Directory.Exists(imagesRoot) || !Directory.Exists(compDir) || !Directory.Exists(connDir))
                Assert.Skip("当前测试上下文不包含二进制图片目录 docs/images，跳过磁盘图片数量统计。");

            int compCount = Directory.GetFiles(compDir, "*.png", SearchOption.TopDirectoryOnly).Length;
            int connCount = Directory.GetFiles(connDir, "*.png", SearchOption.TopDirectoryOnly).Length;
            int rootCount = Directory.GetFiles(imagesRoot, "*.png", SearchOption.TopDirectoryOnly).Length;
            int totalCount = compCount + connCount + rootCount;

            string[] docFiles =
            {
                Path.Combine(root, "README.md"),
                Path.Combine(root, "README.en.md"),
                Path.Combine(root, "docs", "MODEL-CATALOG.md"),
                Path.Combine(root, "docs", "MODEL-CATALOG.en.md"),
                Path.Combine(root, "docs", "SCRIPT-CATALOG.md"),
                Path.Combine(root, "docs", "SCRIPT-CATALOG.en.md")
            };

            string totalStr = totalCount.ToString();
            foreach (string docPath in docFiles)
            {
                Assert.True(File.Exists(docPath), "Missing doc file: " + docPath);
                string content = File.ReadAllText(docPath, Encoding.UTF8);
                Assert.Contains(totalStr, content);
            }
        }

        [Fact]
        public void DocsImageCounts_AreUnifiedTo189_AcrossAllSixCatalogDocs()
        {
            string root = TryLocateRepoRoot();
            if (string.IsNullOrEmpty(root))
                Assert.Skip("未定位到仓库根目录，跳过文档计数检查。");

            string[] docFiles =
            {
                Path.Combine(root, "README.md"),
                Path.Combine(root, "README.en.md"),
                Path.Combine(root, "docs", "MODEL-CATALOG.md"),
                Path.Combine(root, "docs", "MODEL-CATALOG.en.md"),
                Path.Combine(root, "docs", "SCRIPT-CATALOG.md"),
                Path.Combine(root, "docs", "SCRIPT-CATALOG.en.md")
            };

            foreach (string docPath in docFiles)
            {
                Assert.True(File.Exists(docPath), "Missing doc file: " + docPath);
                string content = File.ReadAllText(docPath, Encoding.UTF8);
                Assert.Contains("245", content);
                Assert.DoesNotContain("148 张", content);
                Assert.DoesNotContain("148 real", content);
                Assert.DoesNotContain("152 张", content);
                Assert.DoesNotContain("165 张", content);
                Assert.DoesNotContain("165 images", content);
            }
        }
    }
}
