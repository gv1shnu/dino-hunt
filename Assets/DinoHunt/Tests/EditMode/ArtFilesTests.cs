using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace DinoHunt.Tests
{
    /// <summary>Models and textures live in Git LFS. A checkout without it leaves a small text file in place of each.</summary>
    public sealed class ArtFilesTests
    {
        [Test]
        public void ModelsAndTextures_AreTheRealFiles()
        {
            int looked = 0;
            foreach (string path in Directory.GetFiles(Path.Combine(Application.dataPath, "DinoHunt/Art"), "*", SearchOption.AllDirectories))
            {
                string kind = Path.GetExtension(path).ToLowerInvariant();
                if (kind != ".fbx" && kind != ".glb" && kind != ".png") continue;
                looked++;
                var start = new byte[24];
                using (FileStream file = File.OpenRead(path)) file.Read(start, 0, start.Length);
                Assert.IsFalse(Encoding.ASCII.GetString(start).StartsWith("version https://git-lfs"),
                    Path.GetFileName(path) + " was not fetched: run git lfs pull");
            }
            Assert.Greater(looked, 0, "no art was found to look at");
        }
    }
}
