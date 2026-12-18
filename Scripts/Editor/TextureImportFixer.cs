using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace RoverHaven.EditorTools
{
    /// <summary>
    /// 贴图导入一键修复（SPEC_3D资产管线规范 5.2）。
    /// 按文件名后缀自动判定用途并设置正确的色彩空间 / 法线标记 / 平铺 / Mipmap：
    ///   *_albedo / *_basecolor        → Default, sRGB 开
    ///   *_normal                      → Normal Map 类型（导入器自动转线性与 Unity 法线格式）
    ///   *_orm / *_rm                  → Default, sRGB 关（线性数据）
    ///   *_mask / *_metallicgloss      → Default, sRGB 关（R=金属度, A=光滑度）
    /// 用法：Project 窗口选中若干贴图 → 菜单 Tools/末日基地车/…
    /// </summary>
    public static class TextureImportFixer
    {
        const string MenuRoot = "Tools/末日基地车/";

        [MenuItem(MenuRoot + "贴图导入一键修复（选中）", false, 100)]
        static void FixSelected()
        {
            var paths = new List<string>();
            foreach (var obj in Selection.objects)
            {
                string p = AssetDatabase.GetAssetPath(obj);
                if (string.IsNullOrEmpty(p)) continue;
                if (AssetDatabase.IsValidFolder(p)) paths.AddRange(CollectTextures(p));
                else if (IsTexture(p)) paths.Add(p);
            }
            Apply(paths, false);
        }

        [MenuItem(MenuRoot + "贴图导入一键修复（全部美术贴图）", false, 101)]
        static void FixAllArt()
        {
            Apply(CollectTextures("Assets/Art"), false);
        }

        [MenuItem(MenuRoot + "法线翻转绿通道（选中，DirectX 源用）", false, 120)]
        static void FlipGreenSelected()
        {
            var paths = new List<string>();
            foreach (var obj in Selection.objects)
            {
                string p = AssetDatabase.GetAssetPath(obj);
                if (string.IsNullOrEmpty(p)) continue;
                if (AssetDatabase.IsValidFolder(p)) paths.AddRange(CollectTextures(p));
                else if (IsTexture(p)) paths.Add(p);
            }
            Apply(paths, true);
        }

        static bool IsTexture(string path)
        {
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            return ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".tga" || ext == ".psd" || ext == ".tif" || ext == ".exr";
        }

        static List<string> CollectTextures(string folder)
        {
            var list = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (IsTexture(p)) list.Add(p);
            }
            return list;
        }

        static void Apply(List<string> paths, bool flipGreen)
        {
            var report = new StringBuilder();
            int fixedCount = 0, skipped = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var path in paths)
                {
                    var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (ti == null) { skipped++; continue; }

                    string name = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                    bool changed = false;

                    if (name.EndsWith("_normal") || name.EndsWith("_nrm") || name.EndsWith("_normalmap"))
                    {
                        if (ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
                        if (flipGreen && !ti.flipGreenChannel) { ti.flipGreenChannel = true; changed = true; }
                        if (!flipGreen && ti.flipGreenChannel) { ti.flipGreenChannel = false; changed = true; }
                        report.AppendLine("法线  " + name);
                    }
                    else if (name.EndsWith("_orm") || name.EndsWith("_rm") || name.EndsWith("_mask") || name.EndsWith("_metallicgloss"))
                    {
                        if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; changed = true; }
                        if (ti.sRGBTexture) { ti.sRGBTexture = false; changed = true; }   // 线性数据
                        report.AppendLine("线性  " + name);
                    }
                    else if (name.EndsWith("_albedo") || name.EndsWith("_basecolor") || name.EndsWith("_diffuse"))
                    {
                        if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; changed = true; }
                        if (!ti.sRGBTexture) { ti.sRGBTexture = true; changed = true; }   // 固有色
                        report.AppendLine("sRGB  " + name);
                    }
                    else
                    {
                        skipped++;
                        continue;   // 命名不含用途后缀，不动它（避免误改 UI 图等）
                    }

                    // 3D 资产通用：平铺 + Mipmap（地形尤其依赖 Repeat，否则接缝拉伸）
                    if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; changed = true; }
                    if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; changed = true; }

                    if (changed) { ti.SaveAndReimport(); fixedCount++; }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.Refresh();
            }

            string msg = "扫描 " + paths.Count + " 张，修改 " + fixedCount + " 张，跳过 " + skipped + " 张（命名无用途后缀）。\n\n" + report;
            Debug.Log("[贴图导入修复]\n" + msg);
            EditorUtility.DisplayDialog("贴图导入一键修复", msg.Length > 1500 ? msg.Substring(0, 1500) + "\n…（完整列表见 Console）" : msg, "确定");
        }
    }
}
