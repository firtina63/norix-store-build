using System.Numerics;
using Norixium.Core.Numerics;

namespace Norixium.RHI.Camera;

public sealed class NorixiumCamera
{
    public Vector3 Position { get; set; } = Vector3.Zero;
    public float YawDegrees { get; set; } = -90f;
    public float PitchDegrees { get; set; } = 0f;
    public float FieldOfViewDegrees { get; set; } = 70f;
    public float NearPlane { get; set; } = 0.08f;
    public float FarPlane { get; set; } = 1024f;

    public Vector3 Forward
    {
        get
        {
            float yaw = YawDegrees * NorixiumMathUtil.DegToRad;
            float pitch = PitchDegrees * NorixiumMathUtil.DegToRad;
            return Vector3.Normalize(new Vector3(MathF.Cos(pitch) * MathF.Cos(yaw), MathF.Sin(pitch), MathF.Cos(pitch) * MathF.Sin(yaw)));
        }
    }

    public Vector3 Right => Vector3.Normalize(Vector3.Cross(Forward, Vector3.UnitY));
    public Vector3 Up => Vector3.Normalize(Vector3.Cross(Right, Forward));

    public void Rotate(float deltaYaw, float deltaPitch)
    {
        YawDegrees = (YawDegrees + deltaYaw) % 360f;
        PitchDegrees = Math.Clamp(PitchDegrees + deltaPitch, -89.5f, 89.5f);
    }

    public Matrix4x4 GetViewMatrix() => Matrix4x4.CreateLookAt(Position, Position + Forward, Vector3.UnitY);

    public Matrix4x4 GetPerspectiveMatrix(float aspect)
    {
        float f = 1f / MathF.Tan((FieldOfViewDegrees * NorixiumMathUtil.DegToRad) * 0.5f);
        float nf = NearPlane - FarPlane;
        return new Matrix4x4(
            f / Math.Max(0.01f, aspect), 0f, 0f, 0f,
            0f, f, 0f, 0f,
            0f, 0f, (FarPlane + NearPlane) / nf, -1f,
            0f, 0f, (2f * FarPlane * NearPlane) / nf, 0f);
    }

    public static Matrix4x4 CreateOrthographic(float left, float right, float bottom, float top, float near, float far)
    {
        float rl = right - left, tb = top - bottom, fn = far - near;
        return new Matrix4x4(
            2f / rl, 0f, 0f, 0f,
            0f, 2f / tb, 0f, 0f,
            0f, 0f, -2f / fn, 0f,
            -(right + left) / rl, -(top + bottom) / tb, -(far + near) / fn, 1f);
    }

    public Frustum3D ExtractFrustum(float aspect) => new(GetViewMatrix() * GetPerspectiveMatrix(aspect));

    public Ray3D RayFromNdc(float ndcX, float ndcY, float aspect)
    {
        Matrix4x4 vp = GetViewMatrix() * GetPerspectiveMatrix(aspect);
        Matrix4x4.Invert(vp, out var invVp);
        Vector4 nearH = Vector4.Transform(new Vector4(ndcX, ndcY, -1f, 1f), invVp);
        Vector4 farH = Vector4.Transform(new Vector4(ndcX, ndcY, 1f, 1f), invVp);
        Vector3 n = new Vector3(nearH.X, nearH.Y, nearH.Z) / nearH.W;
        Vector3 f = new Vector3(farH.X, farH.Y, farH.Z) / farH.W;
        return new Ray3D(n, Vector3.Normalize(f - n));
    }
}
