namespace EgeUltra.Informatics.Algorithms;

public sealed record GraphEdge(string From, string To, double Weight = 1);
public sealed record GraphPath(IReadOnlyList<string> Vertices, double TotalWeight)
{
    public bool Found => Vertices.Count > 0;
}

public sealed class GraphAlgorithms
{
    public GraphPath BreadthFirstSearch(IEnumerable<GraphEdge> edges, string start, string target)
    {
        var graph = BuildAdjacency(edges);
        if (!graph.ContainsKey(start) || !graph.ContainsKey(target)) return new GraphPath(Array.Empty<string>(), 0);
        var queue = new Queue<string>();
        var previous = new Dictionary<string, string?>(StringComparer.Ordinal) { [start] = null };
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current == target)
            {
                var path = Reconstruct(previous, start, target);
                return new GraphPath(path, Math.Max(0, path.Count - 1));
            }
            foreach (var neighbor in graph[current].OrderBy(value => value, StringComparer.Ordinal))
            {
                if (previous.ContainsKey(neighbor)) continue;
                previous[neighbor] = current;
                queue.Enqueue(neighbor);
            }
        }
        return new GraphPath(Array.Empty<string>(), 0);
    }

    public IReadOnlyList<string> DepthFirstSearch(IEnumerable<GraphEdge> edges, string start)
    {
        var graph = BuildAdjacency(edges);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var order = new List<string>();
        Visit(start);
        return order;

        void Visit(string vertex)
        {
            if (!visited.Add(vertex)) return;
            order.Add(vertex);
            if (!graph.TryGetValue(vertex, out var neighbors)) return;
            foreach (var neighbor in neighbors.OrderBy(value => value, StringComparer.Ordinal)) Visit(neighbor);
        }
    }

    public GraphPath Dijkstra(IEnumerable<GraphEdge> edges, string start, string target)
    {
        if (edges.Any(edge => edge.Weight < 0)) throw new ArgumentException("Dijkstra requires non-negative weights.", nameof(edges));
        var graph = BuildWeightedAdjacency(edges);
        var distances = new Dictionary<string, double>(StringComparer.Ordinal);
        var previous = new Dictionary<string, string?>(StringComparer.Ordinal);
        var unvisited = new HashSet<string>(graph.Keys, StringComparer.Ordinal);
        foreach (var vertex in unvisited) distances[vertex] = double.PositiveInfinity;
        if (!distances.ContainsKey(start) || !distances.ContainsKey(target)) return new GraphPath(Array.Empty<string>(), 0);
        distances[start] = 0;
        previous[start] = null;
        while (unvisited.Count > 0)
        {
            var current = unvisited.OrderBy(vertex => distances[vertex]).ThenBy(vertex => vertex, StringComparer.Ordinal).First();
            unvisited.Remove(current);
            if (double.IsPositiveInfinity(distances[current])) break;
            if (current == target) break;
            foreach (var edge in graph[current])
            {
                if (!unvisited.Contains(edge.To)) continue;
                var candidate = distances[current] + edge.Weight;
                if (candidate >= distances[edge.To]) continue;
                distances[edge.To] = candidate;
                previous[edge.To] = current;
            }
        }
        return double.IsPositiveInfinity(distances[target])
            ? new GraphPath(Array.Empty<string>(), 0)
            : new GraphPath(Reconstruct(previous, start, target), distances[target]);
    }

    private static Dictionary<string, List<string>> BuildAdjacency(IEnumerable<GraphEdge> edges)
    {
        var graph = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var edge in edges)
        {
            Add(graph, edge.From, edge.To);
            Add(graph, edge.To, edge.From);
        }
        return graph;
    }

    private static Dictionary<string, List<GraphEdge>> BuildWeightedAdjacency(IEnumerable<GraphEdge> edges)
    {
        var graph = new Dictionary<string, List<GraphEdge>>(StringComparer.Ordinal);
        foreach (var edge in edges)
        {
            if (!graph.TryGetValue(edge.From, out var from)) graph[edge.From] = from = new List<GraphEdge>();
            if (!graph.TryGetValue(edge.To, out var to)) graph[edge.To] = to = new List<GraphEdge>();
            from.Add(edge);
            to.Add(new GraphEdge(edge.To, edge.From, edge.Weight));
        }
        return graph;
    }

    private static void Add(Dictionary<string, List<string>> graph, string from, string to)
    {
        if (!graph.TryGetValue(from, out var list)) graph[from] = list = new List<string>();
        if (!list.Contains(to, StringComparer.Ordinal)) list.Add(to);
        if (!graph.ContainsKey(to)) graph[to] = new List<string>();
    }

    private static IReadOnlyList<string> Reconstruct(IReadOnlyDictionary<string, string?> previous, string start, string target)
    {
        if (!previous.ContainsKey(target)) return Array.Empty<string>();
        var path = new List<string>();
        string? current = target;
        while (current is not null)
        {
            path.Add(current);
            if (current == start) break;
            current = previous.GetValueOrDefault(current);
        }
        path.Reverse();
        return path[0] == start ? path : Array.Empty<string>();
    }
}
