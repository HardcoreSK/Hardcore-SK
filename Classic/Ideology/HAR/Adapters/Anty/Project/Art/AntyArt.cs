using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Verse;

namespace HskAnty;

public sealed class AntyArt : Mod
{
    public AntyArt(ModContentPack mod) : base(mod)
    {
        if (mod.PackageId.Equals("roo.antyracemod",StringComparison.OrdinalIgnoreCase))
            LongEventHandler.ExecuteWhenFinished(() => Install(mod));
    }

    // Only the visible material pass of the Anty content pack. Preserve hair, skin,
    // faces, masks, glows, projectiles, decals, linked walls and all anatomy anchors.
    private static string Material(string k)
    {
        if (k.EndsWith("m",StringComparison.OrdinalIgnoreCase) && k.Contains("_") && !k.EndsWith("farm")
            || k.Contains("Mask") || k.Contains("Glow") || k.Contains("/Tra/") || k.Contains("/Gene/") ||
               k.Contains("/Child/") || k.Contains("_Child_") || k.Contains("/SC/")) return null;
        if (k.StartsWith("UI/Icons/") || k.StartsWith("Icon/")) return "UI/"+k;
        if (k.StartsWith("Things/Building/Production/") || k.StartsWith("Things/Building/Turret/"))
            return k.Contains("Refleum") || k.Contains("Aphid") ? k+"/Glass" : k;
        if (k.StartsWith("Things/Weapons/AT_") || k.EndsWith("/AcidCross") ||
            k.EndsWith("/Halberd") || k.EndsWith("/Hammer") || k.EndsWith("/Sickle") ||
            k.EndsWith("/RedBurstHalberd")) return "Things/Equipment/"+k;
        if (k.Contains("/Apparel/AT_AP_"))
        {
            if (k.Contains("Glass") || k.Contains("_CO_")) return null;
            if (k.Contains("Power_Head_") || k.Contains("Helm_") || k.Contains("_Head_"))
                return "Things/Apparel/Helmet/"+k;
            if (k.Contains("Power_") || k.Contains("plate") || k.Contains("Flak"))
                return "Things/Apparel/Pack/"+k;
            return "Things/KidFabric/"+k;
        }
        if (k.StartsWith("Things/Item/") && !k.Contains("pheromone"))
            return k.Contains("Egg") || k.Contains("cocoon") ? "Things/Animal/"+k : k;
        if ((k.Contains("/Tails/") || k.Contains("/Ear/")) && !k.Contains("/nob/"))
            return "Things/Animal/"+k;
        if (k.Contains("like/Heads/") && !k.StartsWith("Antylike/") && !k.Contains("Proty"))
            return "Things/Chitin/"+k;
        return null;
    }

    private sealed class Surface
    {
        public string Key;
        public Texture2D Source;
        public int Width, Height;
        public Color32[] Data;
        public Exception Failure;
    }

    // Content packs have loaded by this point. Only access Unity and Verse on the main thread.
    private static void Install(ModContentPack mod)
    {
        if (!LoadedModManager.RunningModsListForReading.Contains(mod)) return;
        long start = Environment.TickCount64;
        var source = mod.GetContentHolder<Texture2D>().contentList;
        
        var buffer = new List<Surface>(16);
        int handled = 0, inherited = 0, masks = 0, empty = 0, failed = 0;
        var parallel = new ParallelOptions { MaxDegreeOfParallelism = 2 };

        void Failure(string key, Exception ex)
        {
            failed++;
            Log.Warning("[HSK Anty] Keeping original " + key + ": " + ex.Message);
        }

        void Flush()
        {
            if (buffer.Count == 0) return;
            Parallel.ForEach(buffer, parallel, s =>
            {
                try { Style.Paint(Material(s.Key), s.Width, s.Height, s.Data); }
                catch (Exception ex) { s.Failure = ex; }
            });
            foreach (Surface s in buffer)
            {
                if (s.Failure != null) { Failure(s.Key, s.Failure); continue; }
                Texture2D output = null;
                try
                {
                    var src = s.Source;
                    bool mip = src.mipmapCount > 1;
                    output = new Texture2D(s.Width, s.Height, TextureFormat.RGBA32, mip);
                    output.name = src.name;
                    output.filterMode = src.filterMode;
                    output.wrapMode = src.wrapMode;
                    output.anisoLevel = src.anisoLevel;
                    output.SetPixels32(s.Data);
                    output.Apply(mip, false);
                    source[s.Key] = output;
                    handled++;
                }
                catch (Exception ex)
                {
                    if (output != null) UnityEngine.Object.Destroy(output);
                    Failure(s.Key, ex);
                }
            }
            buffer.Clear();
        }

        foreach (var kv in source.ToArray())
        {
            string key = kv.Key;
            Texture2D tex = kv.Value;
            var winner = ContentFinder<Texture2D>.Get(key, false);
            if (!ReferenceEquals(winner, tex))
            {
                inherited++;
                continue;
            }
            if (Style.IsMask(key) || Material(key)==null) { masks++; continue; }
            try
            {
                var pixels = tex.GetPixels32();
                if (pixels == null || pixels.Length != tex.width * tex.height)
                    throw new InvalidOperationException("unexpected pixel count");
                // Keep transparent attachment layers empty.
                if (!Array.Exists(pixels, c => c.a != 0)) { empty++; continue; }
                buffer.Add(new Surface { Key = key, Source = tex, Width = tex.width,
                    Height = tex.height, Data = pixels });
            }
            catch (Exception ex) { Failure(key, ex); }
            if (buffer.Count == 16) Flush();
        }
        Flush();
        Log.Message($"[HSK Anty] {source.Count} paths: {handled} materials, " +
            $"{masks} protected layers, {empty} transparent, {inherited} other packs, {failed} failed, {Environment.TickCount64 - start} ms.");
    }
}


