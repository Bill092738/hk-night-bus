using System.Numerics;

namespace NightBus.Core;

/// <summary>A tree of triangles that answers one question: does anything stand between two points?</summary>
public sealed class Blockers
{
    private struct Node { public Vector3 Min, Max; public int First, Count; }      // Count 0: children at First and First + 1
    private const int Leaf = 4, Bins = 12;
    private readonly Vector3[] _a, _ab, _ac;
    private readonly Node[] _nodes;
    private int _used = 1;

    /// <param name="corners">Three per triangle.</param>
    public Blockers(IReadOnlyList<Vector3> corners)
    {
        int n = corners.Count / 3;
        var order = new int[n];
        Vector3[] min = new Vector3[n], max = new Vector3[n], mid = new Vector3[n];
        Parallel.For(0, n, i =>
        {
            Vector3 a = corners[i * 3], b = corners[i * 3 + 1], c = corners[i * 3 + 2];
            (order[i], min[i], max[i]) = (i, Vector3.Min(a, Vector3.Min(b, c)), Vector3.Max(a, Vector3.Max(b, c)));
            mid[i] = (min[i] + max[i]) / 2;
        });
        _nodes = new Node[Math.Max(2 * n, 2)];
        Build(0, 0, n);
        (_a, _ab, _ac) = (new Vector3[n], new Vector3[n], new Vector3[n]);
        Parallel.For(0, n, i =>
        {
            int k = order[i] * 3;
            (_a[i], _ab[i], _ac[i]) = (corners[k], corners[k + 1] - corners[k], corners[k + 2] - corners[k]);
        });

        void Build(int node, int first, int count)
        {
            Vector3 lo = new(float.MaxValue), hi = new(float.MinValue), clo = lo, chi = hi;
            for (int i = first; i < first + count; i++)
            {
                int t = order[i];
                lo = Vector3.Min(lo, min[t]); hi = Vector3.Max(hi, max[t]); clo = Vector3.Min(clo, mid[t]); chi = Vector3.Max(chi, mid[t]);
            }
            _nodes[node] = new() { Min = lo, Max = hi, First = first, Count = count };
            if (count <= Leaf) return;
            var size = chi - clo;
            int axis = size.X > size.Y && size.X > size.Z ? 0 : size.Y > size.Z ? 1 : 2;
            float from = clo[axis], width = size[axis];
            if (width < 1e-5f) { if (count > 64) Split(first + count / 2); return; }
            // Surface area heuristic over a few bins along the longest side.
            Span<int> n1 = stackalloc int[Bins];
            Span<Vector3> l1 = stackalloc Vector3[Bins], h1 = stackalloc Vector3[Bins];
            l1.Fill(new(float.MaxValue)); h1.Fill(new(float.MinValue)); n1.Clear();
            for (int i = first; i < first + count; i++)
            {
                int t = order[i], b = Math.Min(Bins - 1, (int)((mid[t][axis] - from) / width * Bins));
                n1[b]++; l1[b] = Vector3.Min(l1[b], min[t]); h1[b] = Vector3.Max(h1[b], max[t]);
            }
            Span<float> right = stackalloc float[Bins];
            Vector3 rl = new(float.MaxValue), rh = new(float.MinValue); int rn = 0;
            for (int b = Bins - 1; b > 0; b--) { rl = Vector3.Min(rl, l1[b]); rh = Vector3.Max(rh, h1[b]); rn += n1[b]; right[b] = rn == 0 ? 0 : Area(rh - rl) * rn; }
            Vector3 ll = new(float.MaxValue), lh = new(float.MinValue); int ln = 0, best = 1; float cost = float.MaxValue;
            for (int b = 1; b < Bins; b++)
            {
                ll = Vector3.Min(ll, l1[b - 1]); lh = Vector3.Max(lh, h1[b - 1]); ln += n1[b - 1];
                if (ln == 0 || ln == count) continue;
                float c = Area(lh - ll) * ln + right[b];
                if (c < cost) (cost, best) = (c, b);
            }
            int m = first;
            for (int i = first; i < first + count; i++)
                if (Math.Min(Bins - 1, (int)((mid[order[i]][axis] - from) / width * Bins)) < best) { (order[i], order[m]) = (order[m], order[i]); m++; }
            Split(m == first || m == first + count ? first + count / 2 : m);

            void Split(int at)
            {
                int kids = Interlocked.Add(ref _used, 2) - 2;
                _nodes[node].First = kids; _nodes[node].Count = 0;
                if (count > 20000) Parallel.Invoke(() => Build(kids, first, at - first), () => Build(kids + 1, at, first + count - at));
                else { Build(kids, first, at - first); Build(kids + 1, at, first + count - at); }
            }
        }
    }

    private static float Area(Vector3 d) => d.X * d.Y + d.Y * d.Z + d.Z * d.X;

    /// <summary>True when a triangle lies between `from` and the point `reach` metres along `dir` (unit length).</summary>
    public bool Between(Vector3 from, Vector3 dir, float reach)
    {
        if (_a.Length == 0 || reach <= 0) return false;
        var inv = new Vector3(1 / dir.X, 1 / dir.Y, 1 / dir.Z);
        Span<int> stack = stackalloc int[96];
        int top = 0, node = 0;
        while (true)
        {
            ref readonly var n = ref _nodes[node];
            Vector3 t0 = (n.Min - from) * inv, t1 = (n.Max - from) * inv, lo = Vector3.Min(t0, t1), hi = Vector3.Max(t0, t1);
            if (Math.Max(Math.Max(lo.X, lo.Y), Math.Max(lo.Z, 0)) <= Math.Min(Math.Min(hi.X, hi.Y), Math.Min(hi.Z, reach)))
            {
                if (n.Count == 0) { stack[top++] = n.First + 1; node = n.First; continue; }
                for (int i = n.First; i < n.First + n.Count; i++)
                {
                    var p = Vector3.Cross(dir, _ac[i]);
                    float det = Vector3.Dot(_ab[i], p);
                    if (Math.Abs(det) < 1e-9f) continue;
                    var s = from - _a[i];
                    float u = Vector3.Dot(s, p) / det;
                    if (u is < 0 or > 1) continue;
                    var q = Vector3.Cross(s, _ab[i]);
                    float v = Vector3.Dot(dir, q) / det, t = Vector3.Dot(_ac[i], q) / det;
                    if (v >= 0 && u + v <= 1 && t > 0 && t < reach) return true;
                }
            }
            if (top == 0) return false;
            node = stack[--top];
        }
    }
}
