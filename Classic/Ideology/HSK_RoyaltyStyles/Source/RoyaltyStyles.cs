using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Verse;

namespace HskRoyal;

public sealed class RoyaltyStyles : Mod
{
    public RoyaltyStyles(ModContentPack mod) : base(mod)
    {
        if (ModsConfig.RoyaltyActive)
            LongEventHandler.ExecuteWhenFinished(() => Install(mod));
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
        var pack = LoadedModManager.RunningModsListForReading.FirstOrDefault(m =>
            string.Equals(m.PackageId, "ludeon.rimworld.royalty", StringComparison.OrdinalIgnoreCase));
        if (pack == null) return;
        long start = Environment.TickCount64;
        var source = pack.GetContentHolder<Texture2D>().contentList;
        var own = mod.GetContentHolder<Texture2D>().contentList;
        var buffer = new List<Surface>(16);
        int handled = 0, inherited = 0, authored = 0, masks = 0, empty = 0, failed = 0;
        var parallel = new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 1, 6) };

        void Failure(string key, Exception ex)
        {
            failed++;
            Log.Warning("[HSK Royalty] Keeping original " + key + ": " + ex.Message);
        }

        void Flush()
        {
            if (buffer.Count == 0) return;
            Parallel.ForEach(buffer, parallel, s =>
            {
                try { Style.Paint(s.Key, s.Width, s.Height, s.Data); }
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
                if (own.TryGetValue(key, out var authoredTexture) && ReferenceEquals(authoredTexture, winner)) authored++;
                else inherited++;
                continue;
            }
            if (Style.IsMask(key)) { masks++; continue; }
            try
            {
                var pixels = tex.GetPixels32();
                if (pixels == null || pixels.Length != tex.width * tex.height)
                    throw new InvalidOperationException("unexpected pixel count");
                // The western orbital targeter is a deliberately blank direction in 1.7.
                if (!Array.Exists(pixels, c => c.a != 0)) { empty++; continue; }
                buffer.Add(new Surface { Key = key, Source = tex, Width = tex.width,
                    Height = tex.height, Data = pixels });
            }
            catch (Exception ex) { Failure(key, ex); }
            if (buffer.Count == 16) Flush();
        }
        Flush();
        Log.Message($"[HSK Royalty] {source.Count} paths: {authored} custom, {handled} materials, " +
            $"{masks} original masks, {empty} transparent, {inherited} other packs, {failed} failed, {Environment.TickCount64 - start} ms.");
    }
}

