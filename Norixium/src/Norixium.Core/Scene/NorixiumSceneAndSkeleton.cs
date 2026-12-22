using System.Numerics;
using Norixium.Core.Numerics;

namespace Norixium.Core.Scene;

public sealed class NorixiumSceneGraph
{
    private readonly List<int> _parents = new();
    private readonly List<Transform3D> _locals = new();
    private readonly List<Matrix4x4> _worlds = new();
    private readonly List<bool> _dirty = new();

    public int NodeCount => _locals.Count;

    public int CreateNode(Transform3D local, int parentIndex = -1)
    {
        if (parentIndex >= _locals.Count) throw new ArgumentOutOfRangeException(nameof(parentIndex));
        int idx = _locals.Count;
        _parents.Add(parentIndex);
        _locals.Add(local);
        _worlds.Add(Matrix4x4.Identity);
        _dirty.Add(true);
        return idx;
    }

    public void SetLocal(int index, in Transform3D local) { _locals[index] = local; _dirty[index] = true; }
    public Transform3D GetLocal(int index) => _locals[index];
    public Matrix4x4 GetWorldMatrix(int index) => _worlds[index];

    public void UpdateTransforms()
    {
        for (int i = 0; i < _locals.Count; i++)
        {
            int p = _parents[i];
            if (_dirty[i] || (p >= 0 && _dirty[p]))
            {
                _dirty[i] = true;
                Matrix4x4 localMat = _locals[i].ToMatrix();
                _worlds[i] = p >= 0 ? localMat * _worlds[p] : localMat;
            }
        }
        for (int i = 0; i < _dirty.Count; i++) _dirty[i] = false;
    }
}

public readonly record struct BoneDef(string Name, int ParentIndex, Transform3D BindPose, Matrix4x4 InverseBindMatrix);
public readonly record struct KeyframeTrs(float TimeSeconds, Transform3D Pose);

public sealed class BoneAnimationTrack(int boneIndex, KeyframeTrs[] keys)
{
    public int BoneIndex { get; } = boneIndex;
    public KeyframeTrs[] Keys { get; } = keys;

    public Transform3D Sample(float time)
    {
        if (Keys.Length == 0) return Transform3D.Identity;
        if (Keys.Length == 1 || time <= Keys[0].TimeSeconds) return Keys[0].Pose;
        if (time >= Keys[^1].TimeSeconds) return Keys[^1].Pose;

        for (int i = 0; i < Keys.Length - 1; i++)
        {
            if (time >= Keys[i].TimeSeconds && time <= Keys[i + 1].TimeSeconds)
            {
                float span = Math.Max(1e-5f, Keys[i + 1].TimeSeconds - Keys[i].TimeSeconds);
                var poseA = Keys[i].Pose; var poseB = Keys[i + 1].Pose; return Transform3D.Lerp(in poseA, in poseB, (time - Keys[i].TimeSeconds) / span);
            }
        }
        return Keys[^1].Pose;
    }
}

public sealed class AnimationClip(string name, float durationSeconds, bool loop, BoneAnimationTrack[] tracks)
{
    public string Name { get; } = name;
    public float DurationSeconds { get; } = Math.Max(0.001f, durationSeconds);
    public bool Loop { get; } = loop;
    public BoneAnimationTrack[] Tracks { get; } = tracks;

    public void SampleInto(float timeSeconds, Span<Transform3D> outPoses)
    {
        float t = Loop ? (timeSeconds % DurationSeconds) : Math.Clamp(timeSeconds, 0f, DurationSeconds);
        if (t < 0f) t += DurationSeconds;
        for (int i = 0; i < Tracks.Length; i++)
        {
            int bi = Tracks[i].BoneIndex;
            if ((uint)bi < (uint)outPoses.Length) outPoses[bi] = Tracks[i].Sample(t);
        }
    }
}

public sealed class NorixiumSkeleton
{
    private readonly BoneDef[] _bones;
    private readonly Transform3D[] _localPoses;
    private readonly Matrix4x4[] _modelMatrices;
    private readonly Matrix4x4[] _skinPalette;

    public int BoneCount => _bones.Length;
    public ReadOnlySpan<Matrix4x4> ModelMatrices => _modelMatrices;
    public ReadOnlySpan<Matrix4x4> SkinningPalette => _skinPalette;

    public NorixiumSkeleton(BoneDef[] bones)
    {
        _bones = bones;
        _localPoses = new Transform3D[bones.Length];
        _modelMatrices = new Matrix4x4[bones.Length];
        _skinPalette = new Matrix4x4[bones.Length];
        ResetToBindPose();
    }

    public void ResetToBindPose() { for (int i = 0; i < _bones.Length; i++) _localPoses[i] = _bones[i].BindPose; Evaluate(); }

    public void ApplyClip(AnimationClip clip, float timeSeconds)
    {
        for (int i = 0; i < _bones.Length; i++) _localPoses[i] = _bones[i].BindPose;
        clip.SampleInto(timeSeconds, _localPoses);
        Evaluate();
    }

    public void BlendClips(AnimationClip clipA, float timeA, AnimationClip clipB, float timeB, float weight)
    {
        Span<Transform3D> pA = _bones.Length <= 64 ? stackalloc Transform3D[_bones.Length] : new Transform3D[_bones.Length];
        Span<Transform3D> pB = _bones.Length <= 64 ? stackalloc Transform3D[_bones.Length] : new Transform3D[_bones.Length];
        for (int i = 0; i < _bones.Length; i++) { pA[i] = _bones[i].BindPose; pB[i] = _bones[i].BindPose; }
        clipA.SampleInto(timeA, pA);
        clipB.SampleInto(timeB, pB);
        float w = Math.Clamp(weight, 0f, 1f);
        for (int i = 0; i < _bones.Length; i++) _localPoses[i] = Transform3D.Lerp(in pA[i], in pB[i], w);
        Evaluate();
    }

    public void Evaluate()
    {
        for (int i = 0; i < _bones.Length; i++)
        {
            Matrix4x4 m = _localPoses[i].ToMatrix();
            int p = _bones[i].ParentIndex;
            _modelMatrices[i] = (p >= 0 && p < i) ? m * _modelMatrices[p] : m;
            _skinPalette[i] = _bones[i].InverseBindMatrix * _modelMatrices[i];
        }
    }
}
