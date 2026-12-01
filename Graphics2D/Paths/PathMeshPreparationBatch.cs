namespace SilkyUIFramework.Graphics2D.Paths;

/// <summary>收集一轮 CPU 网格计算；调用方在同一线程收集、执行和发布结果，不得嵌套使用。</summary>
public sealed class PathMeshPreparationBatch
{
    private readonly List<Request> _requests = [];

    /// <summary>待重建任务达到此数量时启用并行，至少为 2。</summary>
    public int ParallelThreshold { get; set; } = 8;

    /// <summary>最大并行度；默认最多四路，并保留处理器余量。</summary>
    public int MaxDegreeOfParallelism { get; set; } = Math.Clamp(Environment.ProcessorCount - 1, 1, 4);

    /// <summary>计算函数只能读取固定输入，不得操作控件或图形设备；发布函数在调用线程执行。</summary>
    public void Add(Func<PathMesh> compute, Action<PathMesh> publish)
    {
        ArgumentNullException.ThrowIfNull(compute);
        ArgumentNullException.ThrowIfNull(publish);
        _requests.Add(new Request(compute, publish));
    }

    /// <summary>等待全部计算成功后，按收集顺序发布结果；无论成功与否都释放本轮请求。</summary>
    public void Execute()
    {
        try
        {
            var workers = Math.Clamp(MaxDegreeOfParallelism, 1, Math.Max(1, Environment.ProcessorCount - 1));
            if (_requests.Count >= Math.Max(2, ParallelThreshold) && workers > 1)
                Parallel.For(0, _requests.Count, new ParallelOptions { MaxDegreeOfParallelism = workers },
                    i => _requests[i].Compute());
            else
                foreach (var request in _requests) request.Compute();

            foreach (var request in _requests) request.Publish();
        }
        finally
        {
            Clear();
        }
    }

    /// <summary>丢弃尚未执行的请求，也用于收集阶段异常后的清理。</summary>
    public void Clear() => _requests.Clear();

    private sealed class Request(Func<PathMesh> compute, Action<PathMesh> publish)
    {
        private PathMesh _result;

        public void Compute() => _result = compute();
        public void Publish() => publish(_result);
    }
}
