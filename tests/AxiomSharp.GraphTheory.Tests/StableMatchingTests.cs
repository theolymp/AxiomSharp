using Xunit;

namespace AxiomSharp.GraphTheory.Tests;

public class StableMatchingTests
{
    [Fact]
    public void StableAndBestForProposersAmongAllAssignments()
    {
        var random = new Random(8);
        for (int round = 0; round < 300; round++)
        {
            int p = 1 + round % 4, a = 1 + round / 4 % 3;
            IReadOnlyList<int> Pick(int count) => [.. Enumerable.Range(0, count).OrderBy(_ => random.Next()).Take(random.Next(count / 2, count + 1))];
            var proposers = Enumerable.Range(0, p).ToDictionary(i => i, _ => Pick(a));
            var acceptors = Enumerable.Range(0, a).ToDictionary(i => i, _ => Pick(p));
            var capacities = Enumerable.Range(0, a).ToDictionary(i => i, _ => round % 2 == 0 ? 1 : random.Next(0, 3));

            // every proposer takes one acceptable place or none (-1)
            IEnumerable<int[]> all = [[]];
            for (int i = 0; i < p; i++)
            {
                int who = i;
                all = all.SelectMany(head => proposers[who].Where(x => acceptors[x].Contains(who)).Append(-1).Select(x => head.Append(x).ToArray()));
            }

            List<(int, int)> Pairs(int[] m) => [.. m.Select((x, i) => (i, x)).Where(q => q.x >= 0)];
            var stable = all.Where(m => m.Where(x => x >= 0).CountBy(x => x).All(c => c.Value <= capacities[c.Key]))
                .Where(m => GraphAlgorithms.BlockingPairs(proposers, acceptors, Pairs(m), capacities).Count == 0).ToList();
            var result = GraphAlgorithms.StableMatching(proposers, acceptors, capacities);
            Assert.Empty(GraphAlgorithms.BlockingPairs(proposers, acceptors, result, capacities));
            int Rank(int i, int x) => x < 0 ? int.MaxValue : proposers[i].ToList().IndexOf(x);
            var mine = Enumerable.Range(0, p).Select(i => result.Where(r => r.Proposer == i).Select(r => r.Acceptor).DefaultIfEmpty(-1).Single()).ToArray();
            Assert.All(stable, m => Assert.All(Enumerable.Range(0, p), i => Assert.True(Rank(i, mine[i]) <= Rank(i, m[i]))));
        }
    }

    [Fact]
    public void NoPairBlocksByTheDefinition()
    {
        var random = new Random(13);
        for (int round = 0; round < 2000; round++)
        {
            int p = 1 + random.Next(8), a = 1 + random.Next(5);
            IReadOnlyList<int> Pick(int count) => [.. Enumerable.Range(0, count).OrderBy(_ => random.Next()).Take(random.Next(count + 1))];
            var proposers = Enumerable.Range(0, p).ToDictionary(i => i, _ => Pick(a));
            var acceptors = Enumerable.Range(0, a).ToDictionary(i => i, _ => Pick(p));
            var capacities = Enumerable.Range(0, a).ToDictionary(i => i, _ => random.Next(4));
            var matching = GraphAlgorithms.StableMatching(proposers, acceptors, capacities);

            bool Acceptable(int i, int j) => proposers[i].Contains(j) && acceptors[j].Contains(i);
            int Place<T>(IReadOnlyList<T> list, T item) => list.ToList().IndexOf(item);
            Assert.All(matching, m => Assert.True(Acceptable(m.Proposer, m.Acceptor)));
            Assert.Equal(matching.Count, matching.Select(m => m.Proposer).Distinct().Count());
            Assert.All(capacities, c => Assert.True(matching.Count(m => m.Acceptor == c.Key) <= c.Value));
            for (int i = 0; i < p; i++)
            {
                for (int j = 0; j < a; j++)
                {
                    var own = matching.Where(m => m.Proposer == i).Select(m => m.Acceptor).ToList();
                    var theirs = matching.Where(m => m.Acceptor == j).Select(m => m.Proposer).ToList();
                    bool proposerWants = own.Count == 0 || Place(proposers[i], j) < Place(proposers[i], own[0]);
                    bool acceptorWants = capacities[j] > 0
                        && (theirs.Count < capacities[j] || theirs.Exists(other => Place(acceptors[j], i) < Place(acceptors[j], other)));
                    Assert.False(Acceptable(i, j) && !theirs.Contains(i) && proposerWants && acceptorWants, $"round {round}: ({i}, {j}) blocks");
                }
            }
        }
    }

    [Fact]
    public void BlockingPairsAndInvalidInput()
    {
        var proposers = new Dictionary<string, IReadOnlyList<string>> { ["a"] = ["X", "Y"], ["b"] = ["X", "Y"] };
        var acceptors = new Dictionary<string, IReadOnlyList<string>> { ["X"] = ["a", "b"], ["Y"] = ["a", "b"] };
        // a and X prefer each other to their partners
        Assert.Equal([("a", "X")], GraphAlgorithms.BlockingPairs(proposers, acceptors, [("a", "Y"), ("b", "X")]));
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.BlockingPairs(proposers, acceptors, [("a", "X"), ("b", "X")]));
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.StableMatching(proposers, new Dictionary<string, IReadOnlyList<string>> { ["X"] = [] }));
        Assert.Empty(GraphAlgorithms.StableMatching(new Dictionary<int, IReadOnlyList<int>>(), new Dictionary<int, IReadOnlyList<int>>()));
    }
}
