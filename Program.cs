using System.IO.Pipelines;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http.HttpResults;
using net10.Services;

var builder = WebApplication.CreateSlimBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonSerializerContext.Default);
});

// 加入 gRPC 服務
builder.Services.AddGrpc();

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

Todo[] sampleTodos =
[
    new(1, "Walk the dog"),
    new(2, "Do the dishes", DateOnly.FromDateTime(DateTime.Now)),
    new(3, "Do the laundry", DateOnly.FromDateTime(DateTime.Now.AddDays(1))),
    new(4, "Clean the bathroom"),
    new(5, "Clean the car", DateOnly.FromDateTime(DateTime.Now.AddDays(2)))
];

var todosApi = app.MapGroup("/todos");
todosApi.MapGet("/", () => sampleTodos)
        .WithName("GetTodos");

todosApi.MapGet("/{id}", Results<Ok<Todo>, NotFound> (int id) =>
    sampleTodos.FirstOrDefault(a => a.Id == id) is { } todo
        ? TypedResults.Ok(todo)
        : TypedResults.NotFound())
    .WithName("GetTodoById");

todosApi.MapPost("/", (Todo todo) =>
{
    // In a real app, you'd save the todo to a database here.
    return TypedResults.Created($"/todos/{todo.Id}", todo);
}).WithName("CreateTodo");

// ===== .NET 10 PipeReader/PipeWriter 非同步序列化範例 =====

// 範例 1: 使用 PipeWriter 序列化資料
app.MapGet("/pipe/write-todos", async (HttpContext context) =>
{
    context.Response.ContentType = "application/json";
    var pipeWriter = context.Response.BodyWriter;

    // 使用 PipeWriter 直接序列化，避免額外的記憶體分配
    await JsonSerializer.SerializeAsync(
        pipeWriter, 
        sampleTodos, 
        AppJsonSerializerContext.Default.TodoArray);
    
    await pipeWriter.FlushAsync();
    return Results.Empty;
}).WithName("PipeWriteTodos");

// 範例 2: 使用 PipeReader 反序列化資料
app.MapPost("/pipe/read-todos", async (HttpContext context) =>
{
    var pipeReader = context.Request.BodyReader;
    
    // 使用 PipeReader 直接反序列化
    var todos = await JsonSerializer.DeserializeAsync(
        pipeReader,
        AppJsonSerializerContext.Default.TodoArray);
    
    var response = new ReadTodosResponse(
        "成功讀取資料",
        todos?.Length ?? 0,
        todos ?? Array.Empty<Todo>()
    );
    
    return TypedResults.Ok(response);
}).WithName("PipeReadTodos");

// 範例 3: 模擬大量資料串流處理
app.MapGet("/pipe/stream-large-data", async (HttpContext context) =>
{
    context.Response.ContentType = "application/json";
    var pipeWriter = context.Response.BodyWriter;
    
    // 模擬產生大量資料並直接寫入 PipeWriter
    var largeTodos = Enumerable.Range(1, 10000)
        .Select(i => new Todo(i, $"Task {i}", DateOnly.FromDateTime(DateTime.Now.AddDays(i % 30))))
        .ToArray();
    
    await JsonSerializer.SerializeAsync(
        pipeWriter,
        largeTodos,
        AppJsonSerializerContext.Default.TodoArray);
    
    await pipeWriter.FlushAsync();
    return Results.Empty;
}).WithName("StreamLargeData");

// 範例 4: 自訂 Pipe 處理（展示完整的 Pipe 流程）
app.MapPost("/pipe/transform", async (HttpContext context) =>
{
    var pipe = new Pipe();
    
    // 任務 1: 從請求讀取並寫入 Pipe
    var writingTask = Task.Run(async () =>
    {
        try
        {
            var reader = context.Request.BodyReader;
            
            while (true)
            {
                var result = await reader.ReadAsync();
                var buffer = result.Buffer;
                
                foreach (var segment in buffer)
                {
                    await pipe.Writer.WriteAsync(segment);
                }
                
                reader.AdvanceTo(buffer.End);
                
                if (result.IsCompleted)
                    break;
            }
            
            await pipe.Writer.CompleteAsync();
        }
        catch (Exception ex)
        {
            await pipe.Writer.CompleteAsync(ex);
        }
    });
    
    // 任務 2: 從 Pipe 讀取並反序列化
    var readingTask = Task.Run(async () =>
    {
        try
        {
            var todos = await JsonSerializer.DeserializeAsync(
                pipe.Reader,
                AppJsonSerializerContext.Default.TodoArray);
            
            await pipe.Reader.CompleteAsync();
            return todos;
        }
        catch (Exception ex)
        {
            await pipe.Reader.CompleteAsync(ex);
            throw;
        }
    });
    
    await writingTask;
    var result = await readingTask;
    
    var response = new TransformResponse(
        "資料轉換成功",
        result?.Length ?? 0,
        result ?? Array.Empty<Todo>()
    );
    
    return TypedResults.Ok(response);
}).WithName("PipeTransform");

// 範例 5: 展示效能優勢 - 使用 Pipe vs 傳統 Stream
app.MapGet("/pipe/performance-comparison/{count}", async (int count) =>
{
    var largeTodos = Enumerable.Range(1, count)
        .Select(i => new Todo(i, $"Task {i}", DateOnly.FromDateTime(DateTime.Now.AddDays(i % 30))))
        .ToArray();
    
    Console.WriteLine($"準備序列化 {largeTodos.Length} 筆 Todo 項目進行效能比較...");
    Console.WriteLine("=========================================");
    
    // 強制進行回收，確保測試準確性
    GC.Collect();
    GC.WaitForPendingFinalizers();
    GC.Collect();
    
    // === 測試傳統 MemoryStream 效能 ===
    var memoryBefore = GC.GetTotalMemory(false);
    var gen0Before = GC.CollectionCount(0);
    var gen1Before = GC.CollectionCount(1);
    var gen2Before = GC.CollectionCount(2);
    
    var streamStopwatch = System.Diagnostics.Stopwatch.StartNew();
    using (var ms = new MemoryStream())
    {
        await JsonSerializer.SerializeAsync(
            ms,
            largeTodos,
            AppJsonSerializerContext.Default.TodoArray);
    }
    streamStopwatch.Stop();
    
    var memoryAfterStream = GC.GetTotalMemory(false);
    var gen0AfterStream = GC.CollectionCount(0);
    var gen1AfterStream = GC.CollectionCount(1);
    var gen2AfterStream = GC.CollectionCount(2);
    
    var streamMemoryUsed = memoryAfterStream - memoryBefore;
    var streamGen0Collections = gen0AfterStream - gen0Before;
    var streamGen1Collections = gen1AfterStream - gen1Before;
    var streamGen2Collections = gen2AfterStream - gen2Before;
    
    Console.WriteLine($"MemoryStream 效能:");
    Console.WriteLine($"  - 執行時間: {streamStopwatch.ElapsedMilliseconds} ms");
    Console.WriteLine($"  - 記憶體使用: {streamMemoryUsed / 1024.0:F2} KB ({streamMemoryUsed:N0} bytes)");
    Console.WriteLine($"  - GC 次數: Gen0={streamGen0Collections}, Gen1={streamGen1Collections}, Gen2={streamGen2Collections}");
    
    // 再次進行垃圾回收
    GC.Collect();
    GC.WaitForPendingFinalizers();
    GC.Collect();
    
    // === 測試 PipeWriter 效能 ===
    memoryBefore = GC.GetTotalMemory(false);
    gen0Before = GC.CollectionCount(0);
    gen1Before = GC.CollectionCount(1);
    gen2Before = GC.CollectionCount(2);
    
    var pipeStopwatch = System.Diagnostics.Stopwatch.StartNew();
    var pipe = new Pipe();
    
    // 寫入任務：序列化到 Pipe
    var writingTask = Task.Run(async () =>
    {
        try
        {
            await JsonSerializer.SerializeAsync(
                pipe.Writer, 
                largeTodos, 
                AppJsonSerializerContext.Default.TodoArray);
            
            // 重要：完成寫入，通知 Reader 不會再有更多資料
            await pipe.Writer.CompleteAsync();
        }
        catch (Exception ex)
        {
            await pipe.Writer.CompleteAsync(ex);
        }
    });
    
    // 讀取任務：消費 Pipe 中的資料
    var readingTask = Task.Run(async () =>
    {
        try
        {
            while (true)
            {
                var result = await pipe.Reader.ReadAsync();
                var buffer = result.Buffer;
                
                // 處理接收到的資料
                pipe.Reader.AdvanceTo(buffer.End);
                
                // 如果已經完成，跳出迴圈
                if (result.IsCompleted)
                    break;
            }
            
            await pipe.Reader.CompleteAsync();
        }
        catch (Exception ex)
        {
            await pipe.Reader.CompleteAsync(ex);
        }
    });
    
    // 等待兩個任務都完成
    await Task.WhenAll(writingTask, readingTask);
    pipeStopwatch.Stop();
    
    var memoryAfterPipe = GC.GetTotalMemory(false);
    var gen0AfterPipe = GC.CollectionCount(0);
    var gen1AfterPipe = GC.CollectionCount(1);
    var gen2AfterPipe = GC.CollectionCount(2);
    
    var pipeMemoryUsed = memoryAfterPipe - memoryBefore;
    var pipeGen0Collections = gen0AfterPipe - gen0Before;
    var pipeGen1Collections = gen1AfterPipe - gen1Before;
    var pipeGen2Collections = gen2AfterPipe - gen2Before;
    
    Console.WriteLine($"PipeWriter 效能:");
    Console.WriteLine($"  - 執行時間: {pipeStopwatch.ElapsedMilliseconds} ms");
    Console.WriteLine($"  - 記憶體使用: {pipeMemoryUsed / 1024.0:F2} KB ({pipeMemoryUsed:N0} bytes)");
    Console.WriteLine($"  - GC 次數: Gen0={pipeGen0Collections}, Gen1={pipeGen1Collections}, Gen2={pipeGen2Collections}");
    
    // 再次進行垃圾回收
    GC.Collect();
    GC.WaitForPendingFinalizers();
    GC.Collect();
    
    // === 測試單純的 JsonSerializer.Serialize (同步) 效能 ===
    memoryBefore = GC.GetTotalMemory(false);
    gen0Before = GC.CollectionCount(0);
    gen1Before = GC.CollectionCount(1);
    gen2Before = GC.CollectionCount(2);
    
    var syncStopwatch = System.Diagnostics.Stopwatch.StartNew();
    string jsonString = JsonSerializer.Serialize(
        largeTodos,
        AppJsonSerializerContext.Default.TodoArray);
    syncStopwatch.Stop();
    
    var memoryAfterSync = GC.GetTotalMemory(false);
    var gen0AfterSync = GC.CollectionCount(0);
    var gen1AfterSync = GC.CollectionCount(1);
    var gen2AfterSync = GC.CollectionCount(2);
    
    var syncMemoryUsed = memoryAfterSync - memoryBefore;
    var syncGen0Collections = gen0AfterSync - gen0Before;
    var syncGen1Collections = gen1AfterSync - gen1Before;
    var syncGen2Collections = gen2AfterSync - gen2Before;
    
    Console.WriteLine($"JsonSerializer.Serialize (同步) 效能:");
    Console.WriteLine($"  - 執行時間: {syncStopwatch.ElapsedMilliseconds} ms");
    Console.WriteLine($"  - 記憶體使用: {syncMemoryUsed / 1024.0:F2} KB ({syncMemoryUsed:N0} bytes)");
    Console.WriteLine($"  - GC 次數: Gen0={syncGen0Collections}, Gen1={syncGen1Collections}, Gen2={syncGen2Collections}");
    Console.WriteLine($"  - JSON 字串長度: {jsonString.Length:N0} 字元");
    
    // 計算改善百分比（相對於 MemoryStream）
    var pipeVsStreamTimeImprovement = streamStopwatch.ElapsedMilliseconds > 0 
        ? ((double)(streamStopwatch.ElapsedMilliseconds - pipeStopwatch.ElapsedMilliseconds) / streamStopwatch.ElapsedMilliseconds * 100)
        : 0;
    
    var pipeVsStreamMemoryImprovement = streamMemoryUsed > 0
        ? ((double)(streamMemoryUsed - pipeMemoryUsed) / streamMemoryUsed * 100)
        : 0;
    
    var syncVsStreamTimeImprovement = streamStopwatch.ElapsedMilliseconds > 0
        ? ((double)(streamStopwatch.ElapsedMilliseconds - syncStopwatch.ElapsedMilliseconds) / streamStopwatch.ElapsedMilliseconds * 100)
        : 0;
    
    var syncVsStreamMemoryImprovement = streamMemoryUsed > 0
        ? ((double)(streamMemoryUsed - syncMemoryUsed) / streamMemoryUsed * 100)
        : 0;
    
    Console.WriteLine("=========================================");
    Console.WriteLine("相對於 MemoryStream 的改善:");
    Console.WriteLine($"  PipeWriter - 時間: {pipeVsStreamTimeImprovement:F2}%, 記憶體: {pipeVsStreamMemoryImprovement:F2}%");
    Console.WriteLine($"  Sync Serialize - 時間: {syncVsStreamTimeImprovement:F2}%, 記憶體: {syncVsStreamMemoryImprovement:F2}%");
    Console.WriteLine("=========================================");
    
    var response = new PerformanceResponse(
        "效能與記憶體比較（三種方法）",
        largeTodos.Length,
        pipeStopwatch.ElapsedMilliseconds,
        streamStopwatch.ElapsedMilliseconds,
        syncStopwatch.ElapsedMilliseconds,
        $"Pipe vs Stream: {pipeVsStreamTimeImprovement:F2}%, Sync vs Stream: {syncVsStreamTimeImprovement:F2}%",
        pipeMemoryUsed,
        streamMemoryUsed,
        syncMemoryUsed,
        $"Pipe vs Stream: {pipeVsStreamMemoryImprovement:F2}%, Sync vs Stream: {syncVsStreamMemoryImprovement:F2}%",
        new GCStats(pipeGen0Collections, pipeGen1Collections, pipeGen2Collections),
        new GCStats(streamGen0Collections, streamGen1Collections, streamGen2Collections),
        new GCStats(syncGen0Collections, syncGen1Collections, syncGen2Collections)
    );
    
    return TypedResults.Ok(response);
}).WithName("PerformanceComparison");

// 範例 6: REST API vs gRPC 效能比較
app.MapGet("/api-comparison/{count}", async (int count) =>
{
    Console.WriteLine($"準備進行 REST API vs gRPC 效能比較 ({count} 筆資料)...");
    Console.WriteLine("=========================================");
    
    var largeTodos = Enumerable.Range(1, count)
        .Select(i => new Todo(i, $"Task {i}", DateOnly.FromDateTime(DateTime.Now.AddDays(i % 30))))
        .ToArray();
    
    // 強制 GC
    GC.Collect();
    GC.WaitForPendingFinalizers();
    GC.Collect();
    
    // === 測試 REST API (JSON 序列化) ===
    var restMemoryBefore = GC.GetTotalMemory(false);
    var restGen0Before = GC.CollectionCount(0);
    var restGen1Before = GC.CollectionCount(1);
    var restGen2Before = GC.CollectionCount(2);
    
    var restStopwatch = System.Diagnostics.Stopwatch.StartNew();
    
    // 模擬 REST API 的 JSON 序列化
    var jsonBytes = JsonSerializer.SerializeToUtf8Bytes(
        largeTodos,
        AppJsonSerializerContext.Default.TodoArray);
    
    restStopwatch.Stop();
    
    var restMemoryAfter = GC.GetTotalMemory(false);
    var restGen0After = GC.CollectionCount(0);
    var restGen1After = GC.CollectionCount(1);
    var restGen2After = GC.CollectionCount(2);
    
    var restMemoryUsed = restMemoryAfter - restMemoryBefore;
    var restGen0Collections = restGen0After - restGen0Before;
    var restGen1Collections = restGen1After - restGen1Before;
    var restGen2Collections = restGen2After - restGen2Before;
    var restPayloadSize = jsonBytes.Length;
    
    Console.WriteLine($"REST API (JSON) 效能:");
    Console.WriteLine($"  - 執行時間: {restStopwatch.ElapsedMilliseconds} ms");
    Console.WriteLine($"  - 記憶體使用: {restMemoryUsed / 1024.0:F2} KB ({restMemoryUsed:N0} bytes)");
    Console.WriteLine($"  - Payload 大小: {restPayloadSize / 1024.0:F2} KB ({restPayloadSize:N0} bytes)");
    Console.WriteLine($"  - GC 次數: Gen0={restGen0Collections}, Gen1={restGen1Collections}, Gen2={restGen2Collections}");
    // 強制 GC
    GC.Collect();
    GC.WaitForPendingFinalizers();
    GC.Collect();
    
    // === 測試 gRPC (Protocol Buffers 序列化) ===
    var grpcMemoryBefore = GC.GetTotalMemory(false);
    var grpcGen0Before = GC.CollectionCount(0);
    var grpcGen1Before = GC.CollectionCount(1);
    var grpcGen2Before = GC.CollectionCount(2);
    
    var grpcStopwatch = System.Diagnostics.Stopwatch.StartNew();
    
    // 轉換為 gRPC 訊息並序列化
    var grpcResponse = new net10.Grpc.GetAllTodosResponse
    {
        TotalCount = largeTodos.Length
    };
    
    foreach (var todo in largeTodos)
    {
        grpcResponse.Todos.Add(new net10.Grpc.TodoItem
        {
            Id = todo.Id,
            Title = todo.Title ?? "",
            DueBy = todo.DueBy?.ToString("yyyy-MM-dd") ?? "",
            IsComplete = todo.IsComplete
        });
    }
    
    // 序列化為 Protocol Buffers 格式
    using var grpcStream = new MemoryStream();
    using var codedOutputStream = new Google.Protobuf.CodedOutputStream(grpcStream);
    grpcResponse.WriteTo(codedOutputStream);
    codedOutputStream.Flush();
    var grpcPayloadSize = (int)grpcStream.Length;
    
    grpcStopwatch.Stop();
    
    var grpcMemoryAfter = GC.GetTotalMemory(false);
    var grpcGen0After = GC.CollectionCount(0);
    var grpcGen1After = GC.CollectionCount(1);
    var grpcGen2After = GC.CollectionCount(2);
    
    var grpcMemoryUsed = grpcMemoryAfter - grpcMemoryBefore;
    var grpcGen0Collections = grpcGen0After - grpcGen0Before;
    var grpcGen1Collections = grpcGen1After - grpcGen1Before;
    var grpcGen2Collections = grpcGen2After - grpcGen2Before;
    
    Console.WriteLine($"gRPC (Protocol Buffers) 效能:");
    Console.WriteLine($"  - 執行時間: {grpcStopwatch.ElapsedMilliseconds} ms");
    Console.WriteLine($"  - 記憶體使用: {grpcMemoryUsed / 1024.0:F2} KB ({grpcMemoryUsed:N0} bytes)");
    Console.WriteLine($"  - Payload 大小: {grpcPayloadSize / 1024.0:F2} KB ({grpcPayloadSize:N0} bytes)");
    Console.WriteLine($"  - GC 次數: Gen0={grpcGen0Collections}, Gen1={grpcGen1Collections}, Gen2={grpcGen2Collections}");
    
    // 計算改善百分比
    var timeImprovement = restStopwatch.ElapsedMilliseconds > 0
        ? ((double)(restStopwatch.ElapsedMilliseconds - grpcStopwatch.ElapsedMilliseconds) / restStopwatch.ElapsedMilliseconds * 100)
        : 0;
    
    var memoryImprovement = restMemoryUsed > 0
        ? ((double)(restMemoryUsed - grpcMemoryUsed) / restMemoryUsed * 100)
        : 0;
    
    var payloadImprovement = restPayloadSize > 0
        ? ((double)(restPayloadSize - grpcPayloadSize) / restPayloadSize * 100)
        : 0;
    
    Console.WriteLine("=========================================");
    Console.WriteLine("gRPC 相對於 REST API 的改善:");
    Console.WriteLine($"  時間: {timeImprovement:F2}%");
    Console.WriteLine($"  記憶體: {memoryImprovement:F2}%");
    Console.WriteLine($"  Payload 大小: {payloadImprovement:F2}%");
    Console.WriteLine("=========================================");
    
    var response = new ApiComparisonResponse(
        "REST API vs gRPC 效能比較",
        largeTodos.Length,
        restStopwatch.ElapsedMilliseconds,
        grpcStopwatch.ElapsedMilliseconds,
        $"{timeImprovement:F2}%",
        restMemoryUsed,
        grpcMemoryUsed,
        $"{memoryImprovement:F2}%",
        restPayloadSize,
        grpcPayloadSize,
        $"{payloadImprovement:F2}%",
        new GCStats(restGen0Collections, restGen1Collections, restGen2Collections),
        new GCStats(grpcGen0Collections, grpcGen1Collections, grpcGen2Collections)
    );
    
    return TypedResults.Ok(response);
}).WithName("ApiComparison");

// 映射 gRPC 服務
app.MapGrpcService<TodoGrpcService>();

// gRPC 端點資訊頁面
app.MapGet("/grpc-info", () =>
{
    var info = new GrpcInfo(
        "gRPC 服務已啟用",
        "http://localhost:5116",
        "todos.TodoService",
        new[]
        {
            "GetAllTodos - Unary RPC",
            "GetTodoById - Unary RPC",
            "CreateTodo - Unary RPC",
            "UpdateTodo - Unary RPC",
            "DeleteTodo - Unary RPC",
            "StreamTodos - Server Streaming RPC",
            "BatchCreateTodos - Client Streaming RPC",
            "SyncTodos - Bidirectional Streaming RPC"
        },
        "請使用 gRPC 客戶端工具（如 grpcurl、BloomRPC、Postman）來測試"
    );
    return TypedResults.Ok(info);
}).WithName("GrpcInfo");

app.Run();

public record Todo(int Id, string? Title, DateOnly? DueBy = null, bool IsComplete = false);

// 回應類別
public record ReadTodosResponse(string Message, int Count, Todo[] Todos);
public record TransformResponse(string Message, int Count, Todo[] Todos);

// GC 統計資料
public record GCStats(
    int Gen0Collections,
    int Gen1Collections,
    int Gen2Collections
);

// 效能比較回應（包含記憶體和 GC 資訊 - 三種方法）
public record PerformanceResponse(
    string Message, 
    int ItemCount, 
    long PipeWriterMs, 
    long MemoryStreamMs,
    long SyncSerializeMs,
    string TimeImprovement,
    long PipeMemoryBytes,
    long StreamMemoryBytes,
    long SyncMemoryBytes,
    string MemoryImprovement,
    GCStats PipeGCStats,
    GCStats StreamGCStats,
    GCStats SyncGCStats
);

// REST API vs gRPC 比較回應
public record ApiComparisonResponse(
    string Message,
    int ItemCount,
    long RestApiMs,
    long GrpcMs,
    string TimeImprovement,
    long RestMemoryBytes,
    long GrpcMemoryBytes,
    string MemoryImprovement,
    long RestPayloadBytes,
    long GrpcPayloadBytes,
    string PayloadImprovement,
    GCStats RestGCStats,
    GCStats GrpcGCStats
);

// gRPC 資訊回應
public record GrpcInfo(
    string Message,
    string Endpoint,
    string Service,
    string[] Methods,
    string Note
);

[JsonSerializable(typeof(Todo[]))]
[JsonSerializable(typeof(ReadTodosResponse))]
[JsonSerializable(typeof(TransformResponse))]
[JsonSerializable(typeof(PerformanceResponse))]
[JsonSerializable(typeof(ApiComparisonResponse))]
[JsonSerializable(typeof(GrpcInfo))]
[JsonSerializable(typeof(GCStats))]
internal partial class AppJsonSerializerContext : JsonSerializerContext
{

}
