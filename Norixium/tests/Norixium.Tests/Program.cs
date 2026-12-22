using System.IO;
using System.Diagnostics;
using System.Numerics;
using System.Text;
using Norixium.Abstractions.Handles;
using Norixium.Abstractions.Jobs;
using Norixium.Abstractions.Rhi;
using Norixium.Abstractions.Systems;
using Norixium.Audio;
using Norixium.Core.Console;
using Norixium.Core.Ecs;
using Norixium.Core.Hashing;
using Norixium.Core.Jobs;
using Norixium.Core.Memory;
using Norixium.Core.Numerics;
using Norixium.Core.Profiling;
using Norixium.Core.Scene;
using Norixium.Core.Serialization;
using Norixium.Core.Storage;
using Norixium.Network;
using Norixium.Physics;
using System.Net.Http;

using System.Net.Http.Headers;

using Norixium.Abstractions.Hybrid;

using Norixium.Core.Assets;

using Norixium.Core.Kernel;

using Norixium.HybridAI;

using Norixium.HybridAI.Diagnostics;

using Norixium.HybridAI.Jobs;

using Norixium.HybridAI.Security;

using Norixium.HybridAI.Studio3D;
using Norixium.HybridAI.Web;

using Norixium.RHI.RenderGraph;
using Norixium.Shell.Host;
using Norixium.Voxel;
using Norixium.NativeBridge;
using System.Windows.Media;

namespace Norixium.Tests;

internal static class Program
{
    private static int _passed;
    private static int _failed;

    private static async Task<int> Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.WriteLine("=====================================================================");
        Console.WriteLine("  NORIXIUM (NORI) v1.2.3 OMNIPLATFORM & APEX STUDIO — 38 PARÇALI DOĞRULAMA PAKETİ");
        Console.WriteLine("=====================================================================");
        var swTotal = Stopwatch.StartNew();

        Run("01. GenerationalPool & Bayat Tutamaç Koruması", TestGenerationalPool);
        Run("02. NativeArena (64B Hizalama/Scope), NativeBuffer & SlabAllocator", TestMemoryAllocators);
        Run("03. DAG JobScheduler (Elmas Bağımlılık, 100K ParallelFor, Hata İzolasyonu)", TestJobScheduler);
        Run("04. ECS (10.000 Varlık, 4-Bileşen Sorgu, Deferred CommandBuffer)", TestEcsAndCommands);
        Run("05. SceneGraph & Skeletal Rig + Keyframe Animasyon Harmanlama", TestSceneAndSkeleton);
        Run("06. NorixiumConsole (CVar Sınırlama, Komut Ayrıştırma, Config Kayıt)", TestConsoleAndCVars);
        Run("07. Fizik (Tünel-Önleyici Swept AABB, Basamak Çıkma, 3D DDA Raycast)", TestPhysicsAndSpatial);
        Run("08. Depolama (BinaryEnvelope CRC Bozulma Tespiti, Vault .bak, Region LRU, BitStream, VFS)", TestStorageAndVfs);
        Run("09. RenderGraph (Topolojik Sıralama, Döngü Reddi, Ölü Geçiş Eleme)", TestRenderGraph);
        Run("10. Ses DSP (WAV Kodlama/Çözme, Biquad + Stereo Reverb Kararlılığı)", TestAudioDsp);
        await RunAsync("11. Ağ (Yerel TCP Sunucu <-> 5 İstemci Eşzamanlılık, CRC, VarInt/Quantize)", TestNetworkLoopbackAsync);
        Run("12. Profiler & Chrome-Trace JSON Dışa Aktarma", TestProfiler);

        Run("13. HybridAI TokenAuthority (SHA-256 Sabit-Zamanlı Doğrulama, Scope, İptal)", TestTokenAuthority);

        Run("14. HybridAI DiagnosticsHub & GPU Donanım Probu (Hata Kaydı, Markdown Rapor)", TestDiagnosticsAndHardware);

        await RunAsync("15. HybridAI AsyncJobQueue (Non-Blocking Eşzamanlılık, % İlerleme, İptal)", TestAsyncJobQueueAsync);

        Run("16. MeshExporter (.GLB -> GlbContainer.Parse Geri Okuma, .OBJ & Binary .STL)", TestMeshExporter);

        await RunAsync("17. LocalHttpServer (REST API, Token Koruması, Job API, Hot-Reload Web)", TestLocalHttpServerAsync);

        await RunAsync("18. NorixiumHybridModule & Kernel Entegrasyonu (1-Satır Bağlama & Konsol)", TestHybridModuleKernelAsync);
        Run("19. v1.2.3 MeshProcessor (Taubin + Arka Çıkıntı Budayıcı + 14-Yönlü AO)", TestV12MeshProcessor);
        Run("20. v1.2.3 Pro cm 3D Boyutlandırma Kuralları & Y=0 Otomatik Zemin", TestV12DimensionRules);
        Run("21. v1.2.3 LOD Retopoloji Sadelestirme & 3D Baskı Analizi", TestV12LodAndPrintCheck);
        Run("22. v1.2.3 AutoRigger (22-Kemikli Humanoid İskelet & Skinning Ağırlık Toplamı=1.0)", TestV12AutoRigger);
        Run("23. v1.2.3 Skinned + PBR + AO .GLB / .OBJ / .STL Dışa Aktarma & Geri Okuma", TestV12SkinnedGlbExport);
        await RunAsync("24. v1.2.3 Studio3D Pipeline & REST API (Demo Sculpt + Capabilities + Dosya İndirme)", TestV12StudioPipelineHttpAsync);
        Run("25. Nori Voxel Dünya, Biyom Üretimi, Fizik & DDA Raycast Etkileşimi", TestVoxelWorldAndPhysics);
        Run("26. Nori Voxel Mesher (Köşe AO + Opak/Yarı-Saydam) & RegionArchive RLE Kaydı", TestVoxelMesherAndRlePersistence);
        Run("27. Nori Çoklu Geçişli RenderGraph (Opak -> Yarı-Saydam -> HUD + Eleme)", TestMultiPassVoxelRenderGraph);
        Run("28. Nori v1.2.3 Sürüm Tutarlılığı, Özel Tema Kaydı & Prosedürel Doku Üreticisi", TestNori12VersionThemesAndTextures);
        Run("29. Nori C++20 NativeBridge ABI & Güvenli C# Fallback Doğrulaması", TestNativeBridgeContractAndFallback);
        Run("30. Nori Godot 4 5x4 Atlas Paketleyici & CCW->CW Sarım Dönüşümü", TestGodotAtlasAndCwConversion);
        Run("31. Nori Gün/Gece Atmosfer, Güneş Yönü & Sis Hesaplayıcısı", TestVoxelAtmosphereDayNightCycle);
        Run("32. Nori Çoklu Platform Bütünlüğü (Kernel + VoxelWorld + NativeBridge)", TestOmniPlatformIntegration);
        Run("33. Nori Greedy Meshing Üçgen Azaltma & Düz Zemin Birleştirme", TestGreedyMeshingReduction);
        Run("34. Nori 16x16x16 Sub-Chunk Kirli Maske & Boş Bölüm Eleme", TestSubChunkDirtyMaskAndEmptySkip);
        Run("35. Nori Akıcı Su Fiziği (Düşey Akış, Yatay Yayılım & Kirli Bölüm)", TestFlowingWaterPhysics);
        Run("36. Nori Prosedürel Ses Klibi Üretimi & WAV16 Kodlama", TestProceduralAudioClipGeneration);
        Run("37. Nori Gölge Haritası Framebuffer & Atmosfer Güneş Yönü Bütünlüğü", TestShadowFramebufferAndAtmosphere);
        await RunAsync("38. v1.2.3 Birleşik .GLB Kayıt & Tek Tık Godot 4 / VoxelSandbox Gönderim Köprüsü", TestV123CombinedGlbAndGodotBridgeAsync);

        swTotal.Stop();
        Console.WriteLine("=====================================================================");
        Console.ForegroundColor = _failed == 0 ? ConsoleColor.Green : ConsoleColor.Red;
        Console.WriteLine($"  SONUÇ: {_passed} BAŞARILI | {_failed} BAŞARISIZ | SÜRE: {swTotal.ElapsedMilliseconds} ms");
        Console.ResetColor();
        Console.WriteLine("=====================================================================");
        return _failed == 0 ? 0 : 1;
    }

    private static void Run(string name, Action test)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            test();
            _passed++;
            Console.ForegroundColor = ConsoleColor.Green;
            Console.Write("[PASS] ");
            Console.ResetColor();
            Console.WriteLine($"{name} ({sw.ElapsedMilliseconds} ms)");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.ForegroundColor = ConsoleColor.Red;
            Console.Write("[FAIL] ");
            Console.ResetColor();
            Console.WriteLine($"{name} -> {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static async Task RunAsync(string name, Func<Task> test)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            await test();
            _passed++;
            Console.ForegroundColor = ConsoleColor.Green;
            Console.Write("[PASS] ");
            Console.ResetColor();
            Console.WriteLine($"{name} ({sw.ElapsedMilliseconds} ms)");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.ForegroundColor = ConsoleColor.Red;
            Console.Write("[FAIL] ");
            Console.ResetColor();
            Console.WriteLine($"{name} -> {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static void Assert(bool cond, string msg)
    {
        if (!cond) throw new InvalidOperationException("Assertion failed: " + msg);
    }

    private static void TestGenerationalPool()
    {
        var pool = new GenerationalPool<int>(8, tag: 7, poolName: "TestPool");
        var h1 = pool.Allocate(42);
        Assert(pool.IsAlive(h1) && pool.GetRef(h1) == 42, "Initial allocate failed");
        Assert(pool.Free(h1, out int removed) && removed == 42, "Free failed");
        Assert(!pool.IsAlive(h1), "Freed handle should not be alive");

        var h2 = pool.Allocate(99);
        Assert(h2.Index == h1.Index && h2.Generation != h1.Generation, "Generation did not increment on slot reuse");
        Assert(!pool.IsAlive(h1) && pool.IsAlive(h2) && pool.GetRef(h2) == 99, "Stale handle protection failed");

        var handles = new List<GenerationalHandle>();
        for (int i = 0; i < 100; i++) handles.Add(pool.Allocate(i));
        Assert(pool.ActiveCount == 101, "Growth active count mismatch");
        foreach (var h in handles) pool.Free(h, out _);
        pool.Free(h2, out _);
        Assert(pool.ActiveCount == 0, "Leak detected after freeing all handles");
    }

    private static unsafe void TestMemoryAllocators()
    {
        using var arena = new NativeArena(1024 * 64);
        void* p1 = arena.Allocate(13, alignment: 64);
        Assert(((nuint)p1 & 63) == 0, "64-byte alignment violated");
        nuint markBefore = arena.UsedBytes;
        using (arena.BeginScope())
        {
            var span = arena.AllocateSpan<int>(256, alignment: 64, zeroInitialize: true);
            Assert(span[0] == 0 && span[255] == 0, "Zero-init failed");
            span[128] = 777;
            Assert(arena.UsedBytes > markBefore, "Arena offset did not advance");
        }
        Assert(arena.UsedBytes == markBefore, "ArenaScope rollback failed");

        using var buf = new NativeBuffer<int>(8);
        for (int i = 0; i < 2000; i++) buf.Add(i * 3);
        Assert(buf.Count == 2000 && buf[1999] == 5997, "NativeBuffer growth integrity failed");

        using var slab = new NativeSlabAllocator(32, 16);
        var ptrs = new nint[16];
        for (int i = 0; i < 16; i++) ptrs[i] = (nint)slab.Rent();
        Assert(slab.AllocatedCount == 16, "Slab full count mismatch");
        for (int i = 0; i < 16; i++) slab.Return((void*)ptrs[i]);
        Assert(slab.AllocatedCount == 0, "Slab return leak");
    }

    private static void TestJobScheduler()
    {
        using var sched = new NorixiumJobScheduler(4);
        int faultCount = 0;
        sched.JobFaulted += _ => Interlocked.Increment(ref faultCount);

        int orderMask = 0;
        var a = sched.Schedule(() => { Thread.Sleep(15); Interlocked.Or(ref orderMask, 1); });
        var b = sched.Schedule(() => { Assert((Volatile.Read(ref orderMask) & 1) != 0, "B ran before A"); Interlocked.Or(ref orderMask, 2); }, a);
        var c = sched.Schedule(() => { Assert((Volatile.Read(ref orderMask) & 1) != 0, "C ran before A"); Interlocked.Or(ref orderMask, 4); }, a);
        var join = sched.CombineDependencies(b, c);
        var d = sched.Schedule(() => { Assert(Volatile.Read(ref orderMask) == 7, "D ran before B & C"); Interlocked.Or(ref orderMask, 8); }, join);
        Assert(sched.Complete(d, 5000), "DAG timed out");
        Assert(orderMask == 15, "DAG final mask mismatch");

        var arr = new int[100_000];
        var pf = sched.ScheduleParallelFor(arr.Length, 1024, (start, end) =>
        {
            for (int i = start; i < end; i++) arr[i] = i + 1;
        });
        Assert(sched.Complete(pf, 5000), "ParallelFor timed out");
        long sum = 0;
        for (int i = 0; i < arr.Length; i++) sum += arr[i];
        Assert(sum == 5_000_050_000L, $"ParallelFor sum mismatch: {sum}");

        var bad = sched.Schedule(() => throw new InvalidOperationException("Simulated fault"));
        var afterBad = sched.Schedule(() => { }, bad);
        Assert(sched.Complete(afterBad, 5000) && faultCount == 1, "Fault isolation failed");
    }

    private struct Pos(float x, float y) { public float X = x, Y = y; }
    private struct Vel(float vx, float vy) { public float Vx = vx, Vy = vy; }
    private struct Tag(int id) { public int Id = id; }
    private struct Health(int hp) { public int Hp = hp; }

    private static void TestEcsAndCommands()
    {
        var world = new NorixiumEcsWorld();
        for (int i = 0; i < 10_000; i++)
        {
            var e = world.CreateEntity();
            world.Set(e, new Pos(i, 0));
            world.Set(e, new Vel(1, 2));
            if ((i & 1) == 0) world.Set(e, new Tag(i));
            if (i % 4 == 0) world.Set(e, new Health(100));
        }
        Assert(world.AliveCount == 10_000, "Spawn count mismatch");

        int q4Count = 0;
        world.Query((Entity e, ref Pos p, ref Vel v, ref Tag t, ref Health h) =>
        {
            p.X += v.Vx;
            q4Count++;
            if (t.Id < 100) world.Commands.DestroyEntity(e);
        });
        Assert(q4Count == 2500, $"4-component query count mismatch: {q4Count}");
        world.FlushCommands();
        Assert(world.AliveCount == 9975, $"CommandBuffer deferred destroy mismatch: {world.AliveCount}");
    }

    private static void TestSceneAndSkeleton()
    {
        var graph = new NorixiumSceneGraph();
        int root = graph.CreateNode(new Transform3D { Position = new Vector3(10, 0, 0), Rotation = Quaternion.Identity, Scale = Vector3.One });
        int child = graph.CreateNode(new Transform3D { Position = new Vector3(0, 5, 0), Rotation = Quaternion.Identity, Scale = Vector3.One }, root);
        graph.UpdateTransforms();
        var childPos = graph.GetWorldMatrix(child).Translation;
        Assert(Vector3.Distance(childPos, new Vector3(10, 5, 0)) < 1e-4f, $"SceneGraph propagation wrong: {childPos}");

        var bones = new[]
        {
            new BoneDef("Root", -1, Transform3D.Identity, Matrix4x4.Identity),
            new BoneDef("Arm", 0, new Transform3D { Position = new Vector3(0, 2, 0), Rotation = Quaternion.Identity, Scale = Vector3.One }, Matrix4x4.CreateTranslation(0, -2, 0))
        };
        var skel = new NorixiumSkeleton(bones);
        var clip = new AnimationClip("Lift", 1.0f, true, [
            new BoneAnimationTrack(1, [
                new KeyframeTrs(0f, new Transform3D { Position = new Vector3(0, 2, 0), Rotation = Quaternion.Identity, Scale = Vector3.One }),
                new KeyframeTrs(1f, new Transform3D { Position = new Vector3(0, 4, 0), Rotation = Quaternion.Identity, Scale = Vector3.One })
            ])
        ]);
        skel.ApplyClip(clip, 0.5f);
        Assert(MathF.Abs(skel.ModelMatrices[1].Translation.Y - 3.0f) < 1e-4f, "Animation interpolation wrong");
    }

    private static void TestConsoleAndCVars()
    {
        var con = new NorixiumConsole();
        var fov = con.RegisterFloat("cam.fov", 70f, 30f, 120f, "Field of view");
        con.Execute("cam.fov 999");
        Assert(MathF.Abs(fov.Value - 120f) < 1e-4f, "CVar clamping failed");
        string cfg = con.SaveConfigText();
        fov.Reset();
        Assert(MathF.Abs(fov.Value - 70f) < 1e-4f, "CVar reset failed");
        con.LoadConfigText(cfg);
        Assert(MathF.Abs(fov.Value - 120f) < 1e-4f, "CVar config reload failed");
        Assert(con.AutoComplete("cam.").Contains("cam.fov"), "Autocomplete failed");
    }

    private sealed class FlatFloorVoxels : IVoxelColliderSource
    {
        public bool IsSolidAt(int x, int y, int z)
        {
            if (y < 0) return true;
            if (x == 5 && y == 0 && z == 0) return true;
            if (x == 10 && y >= 0 && y <= 5) return true;
            return false;
        }
    }

    private static void TestPhysicsAndSpatial()
    {
        var physics = new NorixiumPhysicsWorld { VoxelSource = new FlatFloorVoxels() };
        var body = new PhysicsBody
        {
            Position = new Vector3(0.5f, 3.0f, 0.5f),
            HalfExtents = new Vector3(0.3f, 0.9f, 0.3f),
            StepHeight = 1.05f
        };
        var h = physics.CreateBody(body);

        for (int i = 0; i < 60; i++) physics.Step(1f / 60f);
        Assert(body.IsGrounded && MathF.Abs(body.Position.Y - 0.9f) < 0.02f, $"Gravity/Ground settle failed: Y={body.Position.Y}");

        body.Velocity = new Vector3(600f, 0f, 0f);
        physics.Step(1f / 30f);
        Assert(body.Position.X < 10.0f && body.HitWall, $"Anti-tunneling failed: X={body.Position.X}");

        var dda = VoxelDdaRaycaster.Cast(new Vector3(2.5f, 0.5f, 0.5f), Vector3.UnitX, 10f, physics.VoxelSource);
        Assert(dda.Hit && dda.BlockX == 5 && dda.BlockY == 0 && dda.NormalX == -1 && MathF.Abs(dda.Distance - 2.5f) < 1e-4f, "VoxelDdaRaycaster failed");

        var octree = new Octree3D<int>(new BoundingBox3D(new Vector3(-100), new Vector3(100)));
        for (int i = 0; i < 200; i++)
            octree.Insert(i, BoundingBox3D.FromCenterExtents(new Vector3(i * 0.4f, 0, 0), Vector3.One));
        var hits = new List<int>();
        octree.QueryBox(new BoundingBox3D(new Vector3(-2), new Vector3(2)), hits);
        Assert(hits.Count >= 5, "Octree query count too low");

        physics.DestroyBody(h);
        Assert(physics.BodyCount == 0, "Physics body leak");
    }

    private static void TestStorageAndVfs()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "NorixiumTest_" + Guid.NewGuid().ToString("N"));
        try
        {
            byte[] src = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("NorixiumEngineCRC32Payload!", 40)));
            byte[] packed = BinaryEnvelope.Pack(3, src, compress: true);
            Assert(BinaryEnvelope.TryUnpack(packed, out ushort ver, out byte[] unpacked) && ver == 3 && src.SequenceEqual(unpacked), "BinaryEnvelope roundtrip failed");
            packed[^1] ^= 0xFF;
            Assert(!BinaryEnvelope.TryUnpack(packed, out _, out _), "CRC32 failed to reject corrupted payload");

            var bw = new NorixiumBitWriter();
            bw.WriteBits(5, 3);
            bw.WriteBits(1234, 11);
            bw.WriteBits(0xCAFEBABEu, 32);
            var br = new NorixiumBitReader(bw.ToArray());
            Assert(br.ReadBits(3) == 5 && br.ReadBits(11) == 1234 && br.ReadBits(32) == 0xCAFEBABEu, "BitStream roundtrip failed");

            var vault = new NorixiumVault(Path.Combine(tempDir, "Vault"));
            vault.Set("cfg", "test", new { A = 1 });
            vault.Set("cfg", "test", new { A = 2 });
            File.WriteAllText(Path.Combine(tempDir, "Vault", "cfg", "test.json"), "{CORRUPTED_JSON");
            var recovered = vault.Get<Dictionary<string, int>>("cfg", "test");
            Assert(recovered is not null && recovered["A"] == 1, "Vault .bak failover failed");

            var regions = new NorixiumRegionArchive(Path.Combine(tempDir, "Regions"), maxCachedSectors: 16);
            regions.WriteSector("W1", "L0", -3, 7, 1, src, immediateFlush: false);
            Assert(regions.FlushAll() == 1, "Region flush count mismatch");
            Assert(regions.TryReadSector("W1", "L0", -3, 7, out ushort rv, out byte[] rdata) && rv == 1 && rdata.SequenceEqual(src), "RegionArchive read mismatch");

            string lowDir = Path.Combine(tempDir, "vfs_low");
            string highDir = Path.Combine(tempDir, "vfs_high");
            Directory.CreateDirectory(lowDir); Directory.CreateDirectory(highDir);
            File.WriteAllText(Path.Combine(lowDir, "hello.txt"), "LOW");
            File.WriteAllText(Path.Combine(highDir, "hello.txt"), "HIGH");
            using var vfs = new NorixiumVfs();
            vfs.MountDirectory(lowDir, priority: 0);
            vfs.MountDirectory(highDir, priority: 10);
            Assert(vfs.ReadText("hello.txt") == "HIGH", "VFS priority override failed");
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void TestRenderGraph()
    {
        var rg = new NorixiumRenderGraph();
        rg.AddPass("UnusedDebugPass", [], ["DebugTex"], (_, _) => { });
        rg.AddPass("FinalComposite", ["LitColor"], [NorixiumRenderGraph.BackbufferResource], (_, _) => { });
        rg.AddPass("Lighting", ["ShadowMap", "GBuffer"], ["LitColor"], (_, _) => { });
        rg.AddPass("ShadowPass", [], ["ShadowMap"], (_, _) => { });
        rg.AddPass("GBufferPass", [], ["GBuffer"], (_, _) => { });

        rg.Compile();
        Assert(rg.CulledPassCount == 1, $"Expected 1 dead pass culled, got {rg.CulledPassCount}");
        var order = rg.CompiledPassNames;
        Assert(order.Count == 4 && order[^1] == "FinalComposite", "Topological order invalid");
        int idxLit = order.ToList().IndexOf("Lighting");
        int idxShad = order.ToList().IndexOf("ShadowPass");
        int idxGb = order.ToList().IndexOf("GBufferPass");
        Assert(idxShad < idxLit && idxGb < idxLit, "Dependency order violated");

        var cyclic = new NorixiumRenderGraph();
        cyclic.AddPass("A", ["B_out"], ["A_out", NorixiumRenderGraph.BackbufferResource], (_, _) => { });
        cyclic.AddPass("B", ["A_out"], ["B_out"], (_, _) => { });
        bool threw = false;
        try { cyclic.Compile(); } catch (InvalidOperationException) { threw = true; }
        Assert(threw, "RenderGraph failed to reject cyclic dependency");
    }

    private static void TestAudioDsp()
    {
        var clip = NorixiumAudioClip.SynthesizeSine(440f, 0.1f, 0.7f);
        byte[] wav = clip.ToWav16Bytes();
        var decoded = NorixiumAudioClip.FromWavBytes(wav);
        Assert(decoded.SampleRate == 44100 && decoded.MonoSamples.Length == clip.MonoSamples.Length, "WAV roundtrip length mismatch");

        var bq = new DspBiquad(); bq.SetLowPass(1200f);
        var rev = new DspStereoReverb { Enabled = true, WetMix = 0.4f };
        for (int i = 0; i < decoded.MonoSamples.Length; i++)
        {
            float l = decoded.MonoSamples[i], r = l;
            bq.ProcessStereo(ref l, ref r);
            rev.ProcessStereo(ref l, ref r);
            Assert(!float.IsNaN(l) && !float.IsInfinity(l) && !float.IsNaN(r) && !float.IsInfinity(r), "DSP produced NaN/Inf");
        }
    }

    private static async Task TestNetworkLoopbackAsync()
    {
        static void VerifyPacketCodec()
        {
            var pw = new NorixiumPacketWriter();
            pw.WriteVarInt(-123456);
            pw.WriteQuantizedVector3(new Vector3(12.5f, -4.25f, 99.1f), new Vector3(-200), new Vector3(200));
            pw.WriteString("NorixiumNetOK");
            var pr = new NorixiumPacketReader(pw.ToArray());
            Assert(pr.ReadVarInt() == -123456, "VarInt roundtrip failed");
            var qv = pr.ReadQuantizedVector3(new Vector3(-200), new Vector3(200));
            Assert(Vector3.Distance(qv, new Vector3(12.5f, -4.25f, 99.1f)) < 0.02f, "Quantized Vector3 precision failed");
            Assert(pr.ReadString() == "NorixiumNetOK", "String roundtrip failed");
        }
        VerifyPacketCodec();

        using var server = new NorixiumNetServer(maxPeers: 5);
        server.Start(0);
        int port = server.ListeningPort;

        var clients = new NorixiumNetClient[5];
        for (int i = 0; i < 5; i++)
        {
            clients[i] = new NorixiumNetClient();
            await clients[i].ConnectAsync("127.0.0.1", port);
            await clients[i].SendAsync(1, Encoding.UTF8.GetBytes($"HelloFromPeer_{i}"));
        }

        int receivedFrames = 0;
        var deadline = Environment.TickCount64 + 3000;
        while (receivedFrames < 5 && Environment.TickCount64 < deadline)
        {
            server.PollEvents(ev =>
            {
                if (ev.Type == NetEventType.DataReceived) receivedFrames++;
            });
            await Task.Delay(10);
        }

        foreach (var c in clients) c.Dispose();
        Assert(receivedFrames == 5, $"Expected 5 loopback frames, got {receivedFrames}");
        Assert(server.GetTelemetry().FramesReceived >= 5, "Server telemetry mismatch");
    }

    private static void TestProfiler()
    {
        var prof = new NorixiumProfiler();
        using (prof.BeginScope("Physics.Step")) Thread.SpinWait(500);
        using (prof.BeginScope("Render.Submit")) Thread.SpinWait(500);
        string trace = prof.ExportChromeTraceJson();
        Assert(trace.Contains("\"Physics.Step\"") && trace.Contains("\"Render.Submit\""), "Chrome Trace JSON invalid");
        Assert(prof.GetSnapshot().Count == 2, "Profiler snapshot count mismatch");
    }
    private static void TestTokenAuthority()
    {
        string dir = Path.Combine(Path.GetTempPath(), "norixium_test_tok_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var auth = new NorixiumTokenAuthority(dir);
            string master = auth.EnsureMasterToken();
            Assert(master.StartsWith("nxm_"), "Master token prefix mismatch");
            Assert(auth.Verify(master, "admin", out var mRec) && mRec is not null, "Master verify failed");

            var scoped = auth.IssueToken("AI Worker", new[] { "read", "ai" });
            Assert(auth.Verify(scoped.RawToken, "ai", out _), "Scoped 'ai' verify failed");
            Assert(!auth.Verify(scoped.RawToken, "admin", out _), "Scoped token should NOT pass 'admin'");
            Assert(auth.Revoke(scoped.Id), "Revoke failed");
            Assert(!auth.Verify(scoped.RawToken, "read", out _), "Revoked token still verified");

            // Disk persistence verification
            var authReloaded = new NorixiumTokenAuthority(dir);
            Assert(authReloaded.Verify(master, "admin", out _), "Reloaded master token verify failed");
            Assert(!authReloaded.Verify(scoped.RawToken, "ai", out _), "Revoked token persisted incorrectly");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private static void TestDiagnosticsAndHardware()
    {
        string dir = Path.Combine(Path.GetTempPath(), "norixium_test_diag_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var hub = new NorixiumDiagnosticsHub(dir);
            var e1 = hub.Record(NorixiumDiagnosticSeverity.Error, "Physics", "Test Hatası", "Detay mesajı", "stack");
            Assert(hub.OpenErrorCount == 1, "OpenErrorCount should be 1");
            Assert(hub.SetResolved(e1.Id, true), "SetResolved failed");
            Assert(hub.OpenErrorCount == 0, "OpenErrorCount should be 0 after resolve");

            var hw = hub.ProbeHardware(dir);
            Assert(hw.CpuCores >= 1, "CpuCores invalid");
            var checks = hub.RunSelfTest(dir);
            Assert(checks.Count >= 4, "SelfTest should return at least 4 checks");
            string md = hub.ExportMarkdownReport(onlyOpen: false);
            Assert(md.Contains("Norixium v1.2") && md.Contains("Test Hatası"), "Markdown report incomplete");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private static async Task TestAsyncJobQueueAsync()
    {
        string dir = Path.Combine(Path.GetTempPath(), "norixium_test_jobs_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var hub = new NorixiumDiagnosticsHub(dir);
            using var q = new NorixiumAsyncJobQueue(maxConcurrentJobs: 2, diagnostics: hub);

            string jOk = q.Enqueue("FastJob", "test", async (report, ct) =>
            {
                report(45, "Yarıda");
                await Task.Delay(40, ct);
                return new { value = 42 };
            }, gpuExclusive: true);

            string jCancel = q.Enqueue("LongCancelJob", "test", async (report, ct) =>
            {
                report(10, "Bekliyor");
                await Task.Delay(5000, ct);
                return "never";
            });

            await Task.Delay(25);
            Assert(q.Cancel(jCancel), "Cancel returned false");

            var deadline = Environment.TickCount64 + 3000;
            while (Environment.TickCount64 < deadline)
            {
                var s1 = q.GetJob(jOk);
                var s2 = q.GetJob(jCancel);
                if (s1?.Status == NorixiumAsyncJobStatus.Completed && s2?.Status == NorixiumAsyncJobStatus.Cancelled)
                    break;
                await Task.Delay(20);
            }

            var finalOk = q.GetJob(jOk);
            var finalCan = q.GetJob(jCancel);
            Assert(finalOk is not null && finalOk.Status == NorixiumAsyncJobStatus.Completed && finalOk.ProgressPercent == 100, "FastJob did not complete");
            Assert(finalOk.ResultJson is not null && finalOk.ResultJson.Contains("42"), "FastJob result missing");
            Assert(finalCan is not null && finalCan.Status == NorixiumAsyncJobStatus.Cancelled, "LongCancelJob was not cancelled");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private static void TestMeshExporter()
    {
        var mesh = new NorixiumMeshData
        {
            Name = "NorixiumTestTri",
            Positions = new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(0.5f, 1f, 0.25f)
            },
            Uvs = new[]
            {
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0f)
            },
            Indices = new uint[] { 0, 1, 2 }
        };

        byte[] glb = NorixiumMeshExporter.ExportGlbBytes(mesh);
        var parsed = GlbContainer.Parse(glb);
        Assert(parsed.Version == 2, "GLB version must be 2");
        Assert(parsed.BinaryBuffer.Length > 0, "GLB binary buffer empty");
        Assert(parsed.Metadata.RootElement.GetProperty("meshes")[0].GetProperty("name").GetString() == "NorixiumTestTri", "GLB mesh name mismatch");

        string obj = NorixiumMeshExporter.ExportObjText(mesh);
        Assert(obj.Contains("o NorixiumTestTri") && obj.Contains("f 1/1 2/2 3/3"), "OBJ output invalid");

        byte[] stl = NorixiumMeshExporter.ExportBinaryStlBytes(mesh);
        Assert(stl.Length == 84 + 50, $"Binary STL expected 134 bytes, got {stl.Length}");
    }

    private static async Task TestLocalHttpServerAsync()
    {
        string dir = Path.Combine(Path.GetTempPath(), "norixium_test_http_" + Guid.NewGuid().ToString("N")[..8]);
        string webDir = Path.Combine(dir, "web");
        Directory.CreateDirectory(webDir);
        File.WriteAllText(Path.Combine(webDir, "index.html"), "<html><body>NorixiumHotReloadOK</body></html>");
        try
        {
            var tokens = new NorixiumTokenAuthority(dir);
            string master = tokens.EnsureMasterToken();
            var diag = new NorixiumDiagnosticsHub(dir);
            using var jobs = new NorixiumAsyncJobQueue(2, diag);
            using var srv = new NorixiumLocalHttpServer(tokens, diag, jobs, null, webDir, requireTokenForLocal: true);
            int port = srv.Start(0);
            Assert(port > 0 && srv.IsListening, "Local HTTP server failed to start");

            using var http = new HttpClient();
            // 1. Hot-reload static HTML serving
            string html = await http.GetStringAsync($"{srv.BaseUrl}/index.html");
            Assert(html.Contains("NorixiumHotReloadOK"), "Static HTML failed");

            // 2. Strict token protection (401 without token)
            using var unauthRes = await http.GetAsync($"{srv.BaseUrl}/api/v1/system/status");
            Assert((int)unauthRes.StatusCode == 401, $"Expected 401 without token, got {(int)unauthRes.StatusCode}");

            // 3. Authorized status + demo job via Bearer token
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", master);
            using var okRes = await http.GetAsync($"{srv.BaseUrl}/api/v1/system/status");
            Assert(okRes.IsSuccessStatusCode, "Authorized status failed");

            using var jobStart = await http.PostAsync($"{srv.BaseUrl}/api/v1/jobs/demo", new StringContent("{\"label\":\"LoopbackTest\"}", Encoding.UTF8, "application/json"));
            Assert(jobStart.IsSuccessStatusCode, "Demo job start failed");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private static async Task TestHybridModuleKernelAsync()
    {
        string dir = Path.Combine(Path.GetTempPath(), "norixium_test_mod_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var kernel = new NorixiumKernel(dir);
            var mod = new NorixiumHybridModule(kernel, new NorixiumHybridOptions { StartLocalHttpServer = true, HttpPort = 0 });
            kernel.AppHost.MountModule(mod);

            var resolvedQueue = kernel.Services.Resolve<INorixiumAsyncJobQueue>();
            Assert(ReferenceEquals(resolvedQueue, mod.AsyncJobs), "Service container resolution mismatch");

            string urlOut = kernel.Console.Execute("web.url");
            Assert(urlOut.StartsWith("http://127.0.0.1:"), $"Unexpected web.url output: {urlOut}");

            string gpuOut = kernel.Console.Execute("ai.gpu");
            Assert(gpuOut.Contains("GPU="), $"Unexpected ai.gpu output: {gpuOut}");

            await Task.Delay(20);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private static void TestVoxelWorldAndPhysics()
    {
        var world = new VoxelWorld(seed: 424242L);
        world.EnsureChunkSync(0, 0);
        int surface = world.SampleSurfaceHeight(4, 4, out _);
        Assert(surface >= 6 && surface < VoxelChunk.SizeY - 10, $"Surface height out of bounds: {surface}");

        var physics = new NorixiumPhysicsWorld { VoxelSource = world };
        var body = new PhysicsBody
        {
            Position = new Vector3(4.5f, Math.Max(surface, VoxelWorld.WaterLevel) + 3.0f, 4.5f),
            HalfExtents = new Vector3(0.3f, 0.88f, 0.3f),
            StepHeight = 0.6f
        };
        physics.CreateBody(body);

        for (int i = 0; i < 120; i++)
            physics.Step(1f / 60f);

        Assert(body.IsGrounded, $"Player failed to land on VoxelWorld terrain (Y={body.Position.Y})");

        var hit = VoxelDdaRaycaster.Cast(new Vector3(4.5f, Math.Max(surface, VoxelWorld.WaterLevel) + 5f, 4.5f), -Vector3.UnitY, 20f, world);
        Assert(hit.Hit && hit.NormalY == 1, "VoxelDdaRaycaster downward terrain hit failed");
    }

    private static void TestVoxelMesherAndRlePersistence()
    {
        string dir = Path.Combine(Path.GetTempPath(), "nori_v12_voxel_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var regions = new NorixiumRegionArchive(dir, maxCachedSectors: 16);
            var world = new VoxelWorld(seed: 999L, regions: regions, worldId: "test_nori");
            var chunk = world.EnsureChunkSync(0, 0);

            world.SetBlock(3, 60, 3, VoxelBlockType.Glowstone);
            world.SetBlock(3, 61, 3, VoxelBlockType.Glass);
            var mesh = chunk.BuildMesh(world.GetBlock);
            Assert(mesh.OpaqueIndices.Length > 0 && mesh.TranslucentIndices.Length > 0, "Mesher must produce both opaque and translucent geometry");

            byte[] rle = chunk.SerializeRle();
            var restored = new VoxelChunk(0, 0);
            Assert(restored.DeserializeRle(rle), "Chunk RLE deserialization failed");
            Assert(restored.GetLocal(3, 60, 3) == VoxelBlockType.Glowstone && restored.GetLocal(3, 61, 3) == VoxelBlockType.Glass, "RLE roundtrip block mismatch");

            int saved = world.SaveDirtyChunks();
            Assert(saved == 1, $"Expected 1 saved dirty chunk, got {saved}");

            var worldReloaded = new VoxelWorld(seed: 999L, regions: new NorixiumRegionArchive(dir, maxCachedSectors: 16), worldId: "test_nori");
            worldReloaded.EnsureChunkSync(0, 0);
            Assert(worldReloaded.GetBlock(3, 60, 3) == VoxelBlockType.Glowstone, "RegionArchive chunk reload failed");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private static void TestMultiPassVoxelRenderGraph()
    {
        var rg = new NorixiumRenderGraph();
        rg.AddPass("UnusedShadowDebug", [], ["DebugShadow"], (_, _) => { });
        rg.AddPass("OverlayHud", ["TranslucentColor"], [NorixiumRenderGraph.BackbufferResource], (_, _) => { });
        rg.AddPass("TranslucentPass", ["OpaqueColor", "SceneDepth"], ["TranslucentColor"], (_, _) => { });
        rg.AddPass("OpaquePass", [], ["OpaqueColor", "SceneDepth"], (_, _) => { });

        rg.Compile();
        Assert(rg.CulledPassCount == 1, $"Expected 1 culled pass, got {rg.CulledPassCount}");
        var names = rg.CompiledPassNames;
        Assert(names.Count == 3 && names[0] == "OpaquePass" && names[1] == "TranslucentPass" && names[2] == "OverlayHud",
            $"Unexpected multi-pass order: {string.Join(" -> ", names)}");
    }

    private static void TestNori12VersionThemesAndTextures()
    {
        Assert(NorixiumKernel.EngineVersion.StartsWith("1.2.3"), $"Unexpected EngineVersion: {NorixiumKernel.EngineVersion}");

        var tm = new NorixiumThemeManager();
        Assert(tm.AvailableThemeCount == NorixiumThemeManager.TotalThemeCount, "Initial theme count mismatch");
        int customId = tm.RegisterCustomTheme(new ThemePalette(
            0, "Nori Amethyst",
            Color.FromRgb(18, 12, 28), Color.FromRgb(30, 20, 46), Color.FromRgb(176, 92, 255),
            Colors.White, Color.FromRgb(190, 178, 212), Color.FromRgb(74, 48, 108)));
        Assert(customId == NorixiumThemeManager.TotalThemeCount, "Custom theme ID mismatch");
        Assert(tm.GetTheme(customId).Name == "Nori Amethyst", "Custom theme lookup failed");

        for (int layer = 0; layer < VoxelBlockRegistry.TextureLayerCount; layer++)
        {
            byte[] rgba = VoxelTextureGenerator.GenerateLayerRgba(layer);
            Assert(rgba.Length == VoxelTextureGenerator.TileSize * VoxelTextureGenerator.TileSize * 4, $"Layer {layer} byte size invalid");
        }
    }

    private static void TestNativeBridgeContractAndFallback()
    {
        bool available = NorixiumNativeBridge.EnsureInitialized();
        Assert(!string.IsNullOrWhiteSpace(NorixiumNativeBridge.BackendName), "BackendName must not be empty");
        if (available)
        {
            Assert(NorixiumNativeBridge.NativeAbiVersion == NorixiumNativeBridge.ExpectedAbiVersion, "ABI version mismatch");
            Assert(NorixiumNativeBridge.TrySampleSurfaceHeight(133746L, 4, 4, out int nh) && nh >= 6, "Native surface height failed");
            byte[] buf = new byte[VoxelChunk.Volume];
            Assert(NorixiumNativeBridge.TryGenerateChunk(133746L, 0, 0, buf) && buf[0] == (byte)VoxelBlockType.Bedrock, "Native chunk generation failed");
        }
        else
        {
            Assert(!NorixiumNativeBridge.TrySampleSurfaceHeight(133746L, 4, 4, out _), "Fallback must safely return false without throwing");
        }
    }

    private static void TestGodotAtlasAndCwConversion()
    {
        byte[] atlas = VoxelAtlasPacker.BuildTopDownRgbaAtlas();
        Assert(atlas.Length == VoxelAtlasPacker.AtlasWidth * VoxelAtlasPacker.AtlasHeight * 4, "Atlas byte size mismatch");

        var (u0, v0) = VoxelAtlasPacker.RemapUvToTopDownAtlas(0, 0f, 1f);
        var (u1, v1) = VoxelAtlasPacker.RemapUvToTopDownAtlas(17, 1f, 0f);
        Assert(u0 >= 0f && u0 <= 1f && v0 >= 0f && v0 <= 1f, "Atlas UV layer 0 out of range");
        Assert(u1 >= 0f && u1 <= 1f && v1 >= 0f && v1 <= 1f, "Atlas UV layer 17 out of range");

        uint[] ccw = [0, 1, 2, 0, 2, 3];
        int[] cw = VoxelAtlasPacker.ConvertCcwIndicesToGodotCw(ccw);
        Assert(cw.Length == 6 && cw[0] == 0 && cw[1] == 2 && cw[2] == 1 && cw[3] == 0 && cw[4] == 3 && cw[5] == 2, "CCW->CW triangle flip incorrect");
    }

    private static void TestVoxelAtmosphereDayNightCycle()
    {
        var noon = VoxelAtmosphere.EvaluateAt(12.0f);
        var midnight = VoxelAtmosphere.EvaluateAt(0.0f);
        Assert(noon.SunDirection.Y > 0.7f && noon.DaylightFactor > 0.9f, "Noon sun elevation/daylight invalid");
        Assert(midnight.SunDirection.Y < -0.5f && midnight.DaylightFactor < 0.05f, "Midnight sun elevation/daylight invalid");
        Assert(noon.AmbientStrength > midnight.AmbientStrength, "Noon must be brighter than midnight");

        var atm = new VoxelAtmosphere { TimeOfDayHours = 6.0f, AutoCycle = true, DayLengthSeconds = 24f };
        atm.Advance(6.0);
        Assert(MathF.Abs(atm.TimeOfDayHours - 12.0f) < 0.01f, "Atmosphere time advance mismatch");
    }

    private static void TestOmniPlatformIntegration()
    {
        var world = new VoxelWorld(seed: 133746L, useNativeAccelerator: true);
        var ch = world.EnsureChunkSync(0, 0);
        Assert(!string.IsNullOrWhiteSpace(world.GeneratorBackendName), "GeneratorBackendName empty");
        Assert(ch.GetLocal(0, 0, 0) == VoxelBlockType.Bedrock, "Bedrock missing at chunk origin");
        var mesh = ch.BuildMesh(world.GetBlock);
        Assert(mesh.OpaqueVertices.Length > 0 && mesh.OpaqueIndices.Length > 0, "Opaque mesh empty");
    }

    private static void TestGreedyMeshingReduction()
    {
        // 1. Duz 16x16 tas zemin: Naive 256 yuz (1536 indeks) -> Greedy tek 16x16 quad (6 indeks, >%90 kazanc)
        var flat = new VoxelChunk(0, 0);
        for (int x = 0; x < VoxelChunk.SizeX; x++)
            for (int z = 0; z < VoxelChunk.SizeZ; z++)
                flat.SetLocal(x, 4, z, VoxelBlockType.Stone);

        var flatNaive = flat.BuildSectionMesh(0, (x, y, z) => flat.GetLocal(x, y, z), useGreedyMeshing: false);
        var flatGreedy = flat.BuildSectionMesh(0, (x, y, z) => flat.GetLocal(x, y, z), useGreedyMeshing: true);
        Assert(flatGreedy.OpaqueIndices.Length > 0 && flatGreedy.OpaqueIndices.Length * 5 < flatNaive.OpaqueIndices.Length,
            $"Flat greedy reduction insufficient: greedy={flatGreedy.OpaqueIndices.Length}, naive={flatNaive.OpaqueIndices.Length}");

        // 2. Dogal arazi chunk'i: Greedy Meshing anlamli ucgen azaltmasi saglamali
        var world = new VoxelWorld(seed: 133746L, useNativeAccelerator: false);
        var ch = world.EnsureChunkSync(0, 0);
        var terrainNaive = ch.BuildMesh(world.GetBlock, useGreedyMeshing: false);
        var terrainGreedy = ch.BuildMesh(world.GetBlock, useGreedyMeshing: true);
        Assert(terrainGreedy.OpaqueIndices.Length > 0 && terrainGreedy.OpaqueIndices.Length < terrainNaive.OpaqueIndices.Length,
            $"Terrain greedy mesh did not reduce triangles: greedy={terrainGreedy.OpaqueIndices.Length}, naive={terrainNaive.OpaqueIndices.Length}");
    }

    private static void TestSubChunkDirtyMaskAndEmptySkip()
    {
        var ch = new VoxelChunk(0, 0);
        ch.IsDirty = false;
        Assert(ch.DirtySectionMask == 0, "DirtySectionMask should be 0 after clearing");

        // y=35 -> section 2 (32..47)
        ch.SetLocal(5, 35, 5, VoxelBlockType.Stone);
        Assert(ch.IsSectionDirty(2) && !ch.IsSectionDirty(0) && !ch.IsSectionDirty(7), "Only section 2 should be dirty");

        // y=16 -> section 1 alt siniri: hem section 1 hem section 0 kirli olmali
        ch.IsDirty = false;
        ch.SetLocal(5, 16, 5, VoxelBlockType.Grass);
        Assert(ch.IsSectionDirty(1) && ch.IsSectionDirty(0), "Boundary edit at y=16 must dirty sections 0 and 1");

        // Bos gokyuzu bolumu (section 7: y=112..127) sifir ucgenle hizlica donmeli
        var emptySec = ch.BuildSectionMesh(7, (x, y, z) => ch.GetLocal(x, y, z), useGreedyMeshing: true);
        Assert(emptySec.IsEmpty && !ch.IsSectionDirty(7), "Empty sky section must return empty mesh and clear dirty bit");
    }

    private static void TestFlowingWaterPhysics()
    {
        var world = new VoxelWorld(seed: 133746L, useNativeAccelerator: false);
        var ch = world.EnsureChunkSync(0, 0);
        for (int y = 40; y <= 46; y++)
            world.SetBlock(6, y, 6, VoxelBlockType.Air, markPlayerModified: false);
        world.SetBlock(6, 44, 6, VoxelBlockType.Water, markPlayerModified: true);
        ch.IsDirty = false;

        int moved = 0;
        for (int step = 0; step < 5; step++)
            moved += world.StepWaterSimulation(dt: 0.25f, centerCx: 0, centerCz: 0, maxChunkRadius: 1, maxUpdatesPerStep: 64);

        Assert(moved > 0, "Water should propagate downward/laterally into open air");
        Assert(world.GetBlock(6, 43, 6) == VoxelBlockType.Water, "Water should flow downward into air block below");
        Assert(ch.IsDirty, "Flowing water must mark affected chunk section dirty");
    }

    private static void TestProceduralAudioClipGeneration()
    {
        var samples = new float[4410];
        for (int i = 0; i < samples.Length; i++)
            samples[i] = MathF.Sin(MathF.Tau * 220f * (i / 44100f)) * 0.5f;
        var clip = new NorixiumAudioClip(samples, 44100);
        byte[] wav = clip.ToWav16Bytes();
        Assert(wav.Length == 44 + samples.Length * 2 && wav[0] == (byte)'R' && wav[8] == (byte)'W', "WAV16 header/size invalid");
        var decoded = NorixiumAudioClip.FromWavBytes(wav);
        Assert(decoded.MonoSamples.Length == samples.Length, "WAV16 roundtrip sample count mismatch");
    }

    private static void TestShadowFramebufferAndAtmosphere()
    {
        var desc = new RhiFramebufferDesc(2048, 2048, ColorAttachmentCount: 0, DepthTextureReadable: true);
        Assert(desc.DepthTextureReadable && desc.ColorAttachmentCount == 0 && desc.Width == 2048, "Shadow FBO desc mismatch");
        var day = VoxelAtmosphere.EvaluateAt(12.0f);
        Assert(day.SunDirection.Length() > 0.99f && day.SunIntensity > 0.8f, "Daylight sun vector/intensity invalid");
    }

    // ==================== v1.2 APEX STUDIO 3D ENGINE TESTS (19-24) ====================
    private static void TestV12MeshProcessor()
    {
        var baseMesh = NorixiumMeshProcessor.CreateDemoSculptCharacter(1.70f);
        Assert(baseMesh.Positions.Length > 200 && baseMesh.Indices.Length > 600, "Demo character mesh too small");

        // 1. Taubin smooth preserves bounds & does not introduce NaNs
        var smoothed = NorixiumMeshProcessor.ApplyTaubinSmooth(baseMesh, iterations: 2);
        Assert(smoothed.Positions.Length == baseMesh.Positions.Length, "Taubin changed vertex count");
        foreach (var v in smoothed.Positions)
            Assert(float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z), "NaN vertex after Taubin");

        // 2. 14-direction Geometric AO + Cavity returns valid [0.30..1.00]
        float[] ao = NorixiumMeshProcessor.ComputeGeometricAoAndCavity(smoothed, 14);
        Assert(ao.Length == smoothed.Positions.Length, "AO count mismatch");
        float minAo = ao.Min(), maxAo = ao.Max();
        Assert(minAo >= 0.30f && maxAo <= 1.001f && maxAo > minAo, $"Unexpected AO range [{minAo}, {maxAo}]");

        // 3. Back-spike pruner detects and trims synthetic protruding back tail (-Z)
        var posList = new List<Vector3>(smoothed.Positions);
        var idxList = new List<uint>(smoothed.Indices);
        int spikeStart = posList.Count;
        for (int k = 0; k < 24; k++)
            posList.Add(new Vector3(0.01f * (k % 3), 0.72f, -0.35f - k * 0.03f));
        for (int k = 0; k < 22; k++)
        {
            idxList.Add((uint)(spikeStart + k));
            idxList.Add((uint)(spikeStart + k + 1));
            idxList.Add((uint)(spikeStart + k + 2));
        }
        var spiky = new NorixiumMeshData { Name = "Spiky", Positions = posList.ToArray(), Indices = idxList.ToArray() };
        var cleaned = NorixiumMeshProcessor.PruneBackHallucinationSpikes(spiky, 1.0f, out int pruned);
        Assert(pruned >= 12 && cleaned.Indices.Length < spiky.Indices.Length, $"Back spike was not pruned (pruned={pruned})");
    }

    private static void TestV12DimensionRules()
    {
        var raw = NorixiumMeshProcessor.CreateDemoSculptCharacter(1.20f);
        var scaled185 = NorixiumMeshProcessor.ApplyDimensionRules(raw, NorixiumDimensionRules.Character185Cm);
        var d1 = NorixiumMeshProcessor.GetDimensionsCm(scaled185);
        Assert(MathF.Abs(d1.HeightCm - 185f) < 0.25f, $"Expected 185cm, got {d1.HeightCm:F2}cm");

        float minY = scaled185.Positions.Min(p => p.Y);
        Assert(MathF.Abs(minY) < 0.002f, $"AutoGroundY0 failed: minY={minY}");

        var print18 = NorixiumMeshProcessor.ApplyDimensionRules(scaled185, NorixiumDimensionRules.Print18Cm);
        var d2 = NorixiumMeshProcessor.GetDimensionsCm(print18);
        Assert(MathF.Abs(d2.HeightCm - 18f) < 0.1f, $"Expected 18cm print rule, got {d2.HeightCm:F2}cm");
    }

    private static void TestV12LodAndPrintCheck()
    {
        var mesh = NorixiumMeshProcessor.CreateDemoSculptCharacter(1.70f);
        var lod = NorixiumMeshProcessor.SimplifyMeshLod(mesh, 0.08f);
        Assert(lod.Positions.Length < mesh.Positions.Length && lod.Indices.Length >= 12, "LOD simplification did not reduce mesh");

        var report = NorixiumMeshProcessor.AnalyzePrintReadiness(mesh);
        Assert(report.TriangleCount == mesh.Indices.Length / 3 && report.HeightCm > 165f && report.EstimatedVolumeCm3 > 100f,
            $"Print report invalid: tris={report.TriangleCount}, vol={report.EstimatedVolumeCm3}");
    }

    private static void TestV12AutoRigger()
    {
        var mesh = NorixiumMeshProcessor.CreateDemoSculptCharacter(1.70f);
        var rigged = NorixiumAutoRigger.AutoRigHumanoid(mesh);
        Assert(rigged.Bones.Length == 22 && rigged.Skeleton.BoneCount == 22, $"Expected 22 humanoid bones, got {rigged.Bones.Length}");
        Assert(rigged.RiggedMesh.JointIndices4 is not null && rigged.RiggedMesh.JointWeights4 is not null, "Skinning arrays missing");

        for (int v = 0; v < mesh.Positions.Length; v++)
        {
            float sum = rigged.RiggedMesh.JointWeights4![v * 4]
                      + rigged.RiggedMesh.JointWeights4![v * 4 + 1]
                      + rigged.RiggedMesh.JointWeights4![v * 4 + 2]
                      + rigged.RiggedMesh.JointWeights4![v * 4 + 3];
            Assert(MathF.Abs(sum - 1.0f) < 0.002f, $"Vertex {v} skin weight sum != 1.0 ({sum})");
        }
        rigged.Skeleton.Evaluate();
        Assert(rigged.Skeleton.SkinningPalette.Length == 22, "Skeleton skin palette length mismatch");
    }

    private static void TestV12SkinnedGlbExport()
    {
        var mesh = NorixiumMeshProcessor.CreateDemoSculptCharacter(1.70f);
        mesh = NorixiumMeshProcessor.BakeAoToMesh(mesh);
        var rigged = NorixiumAutoRigger.AutoRigHumanoid(mesh);
        byte[] glb = NorixiumMeshExporter.ExportGlbBytes(rigged.RiggedMesh);

        var parsed = GlbContainer.Parse(glb);
        Assert(parsed.Version == 2, "GLB version != 2");
        string jsonText = parsed.Metadata.RootElement.GetRawText();
        Assert(jsonText.Contains("JOINTS_0") && jsonText.Contains("WEIGHTS_0") && jsonText.Contains("skins") && jsonText.Contains("COLOR_0"),
            "Exported v1.2 GLB missing skinning or COLOR_0 attributes");
    }

    private static async Task TestV12StudioPipelineHttpAsync()
    {
        string dir = Path.Combine(Path.GetTempPath(), "norixium_test_v12_studio_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var kernel = new NorixiumKernel(dir);
            var mod = new NorixiumHybridModule(kernel, new NorixiumHybridOptions { StartLocalHttpServer = true, HttpPort = 0 });
            kernel.AppHost.MountModule(mod);

            using var http = new HttpClient();
            string capsJson = await http.GetStringAsync($"{mod.WebServer.BaseUrl}/api/v1/studio/capabilities");
            Assert(capsJson.Contains("hunyuan3d_mv") && capsJson.Contains("1.2.3-OmniStudio"), "Studio capabilities missing v1.2 engines");

            using var demoRes = await http.PostAsync(
                $"{mod.WebServer.BaseUrl}/api/v1/studio/demo-sculpt",
                new StringContent("{\"name\":\"TestHaku\",\"targetHeightCm\":170,\"enableAutoRig\":true}", Encoding.UTF8, "application/json"));
            Assert(demoRes.IsSuccessStatusCode, "Studio demo-sculpt endpoint failed");

            string modelsJson = await http.GetStringAsync($"{mod.WebServer.BaseUrl}/api/v1/studio/models");
            Assert(modelsJson.Contains("TestHaku"), "Generated model not listed in /api/v1/studio/models");

            var firstModel = mod.Studio3D.ListModels()[0];
            byte[] glbBytes = await http.GetByteArrayAsync($"{mod.WebServer.BaseUrl}/api/v1/studio/files/{Uri.EscapeDataString(firstModel.ColoredGlbFile)}");
            var parsed = GlbContainer.Parse(glbBytes);
            Assert(parsed.Version == 2, "Downloaded Studio3D GLB invalid");

            string consoleOut = kernel.Console.Execute("studio.models");
            Assert(consoleOut.Contains("StudioModels=1"), $"Unexpected studio.models output: {consoleOut}");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private static async Task TestV123CombinedGlbAndGodotBridgeAsync()
    {
        string dir = Path.Combine(Path.GetTempPath(), "norixium_test_v123_bridge_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            Directory.CreateDirectory(Path.Combine(dir, "godot", "Nori.Godot4"));
            Directory.CreateDirectory(Path.Combine(dir, "samples", "Nori.VoxelSandbox"));

            using var kernel = new NorixiumKernel(Path.Combine(dir, "studio_data"));
            var mod = new NorixiumHybridModule(kernel, new NorixiumHybridOptions
            {
                StartLocalHttpServer = true,
                HttpPort = 0,
                SolutionRootDirectory = dir
            });
            kernel.AppHost.MountModule(mod);

            // 1. Export a valid GLB and upload it via /api/v1/studio/save-combined-glb
            var sampleMesh = NorixiumMeshProcessor.CreateDemoSculptCharacter(1.70f);
            byte[] glbRaw = NorixiumMeshExporter.ExportGlbBytes(sampleMesh);
            string b64 = Convert.ToBase64String(glbRaw);

            using var http = new HttpClient();
            string savePayload = $"{{\"name\":\"GodotHero\",\"heightCm\":175,\"hasSkeleton\":true,\"glbBase64\":\"{b64}\"}}";
            using var saveRes = await http.PostAsync(
                $"{mod.WebServer.BaseUrl}/api/v1/studio/save-combined-glb",
                new StringContent(savePayload, Encoding.UTF8, "application/json"));
            Assert(saveRes.IsSuccessStatusCode, "save-combined-glb failed");

            var savedModel = mod.Studio3D.ListModels()[0];
            Assert(savedModel.Name == "GodotHero", "Saved combined model name mismatch");

            // 2. Send model in one click to Godot 4 & VoxelSandbox via /api/v1/studio/send-to-godot
            string sendPayload = $"{{\"fileName\":\"{savedModel.ColoredGlbFile}\",\"sendToGodot\":true,\"sendToVoxelSandbox\":true}}";
            using var sendRes = await http.PostAsync(
                $"{mod.WebServer.BaseUrl}/api/v1/studio/send-to-godot",
                new StringContent(sendPayload, Encoding.UTF8, "application/json"));
            Assert(sendRes.IsSuccessStatusCode, "send-to-godot endpoint failed");

            string godotGlb = Path.Combine(dir, "godot", "Nori.Godot4", "assets", "models", savedModel.ColoredGlbFile);
            string voxelGlb = Path.Combine(dir, "samples", "Nori.VoxelSandbox", "assets", "models", savedModel.ColoredGlbFile);
            Assert(File.Exists(godotGlb), "Godot 4 destination GLB missing");
            Assert(File.Exists(voxelGlb), "VoxelSandbox destination GLB missing");
            Assert(GlbContainer.Parse(File.ReadAllBytes(godotGlb)).Version == 2, "Copied Godot GLB invalid");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
}
