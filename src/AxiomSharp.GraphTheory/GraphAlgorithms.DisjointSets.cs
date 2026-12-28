namespace AxiomSharp.GraphTheory;

public static partial class GraphAlgorithms
{
    // union by rank with path halving; iterative, so long chains cannot overflow the call stack
    internal sealed class DisjointSets(int count)
    {
        private readonly int[] _parent = [.. Enumerable.Range(0, count)];
        private readonly byte[] _rank = new byte[count];

        /// <summary>Joins the sets of two elements; <c>false</c> if they were already one set.</summary>
        public bool Union(int a, int b)
        {
            a = Find(a);
            b = Find(b);
            if (a == b)
            {
                return false;
            }

            if (_rank[a] < _rank[b])
            {
                (a, b) = (b, a);
            }

            _parent[b] = a;
            if (_rank[a] == _rank[b])
            {
                _rank[a]++;
            }

            return true;
        }

        private int Find(int x)
        {
            while (_parent[x] != x)
            {
                x = _parent[x] = _parent[_parent[x]];
            }

            return x;
        }
    }
}
