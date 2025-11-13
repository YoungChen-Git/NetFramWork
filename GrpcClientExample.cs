/*
 * gRPC 客戶端範例程式碼
 * 
 * 注意：此檔案僅供參考，不應在服務端專案中編譯。
 * 要建立 gRPC 客戶端，請按照以下步驟：
 * 
 * 1. 建立新的主控台專案：
 *    dotnet new console -n TodoGrpcClient
 * 
 * 2. 加入必要的 NuGet 套件：
 *    dotnet add package Grpc.Net.Client
 *    dotnet add package Google.Protobuf
 *    dotnet add package Grpc.Tools
 * 
 * 3. 複製 todos.proto 檔案到客戶端專案
 * 
 * 4. 在 .csproj 中加入：
 *    <ItemGroup>
 *      <Protobuf Include="Protos\todos.proto" GrpcServices="Client" />
 *    </ItemGroup>
 * 
 * 5. 使用以下程式碼：
 */

#if false  // 此程式碼僅供參考，不會被編譯

using Grpc.Core;
using Grpc.Net.Client;
using net10.Grpc;

namespace net10.Examples;

/// <summary>
/// gRPC 客戶端範例
/// 展示如何使用 C# 呼叫 gRPC 服務的四種通訊模式
/// 
/// 注意：這是範例程式碼，實際使用時需要：
/// 1. 在專案中加入 <PackageReference Include="Grpc.Net.Client" Version="2.70.0" />
/// 2. 在專案中加入 <Protobuf Include="Protos\todos.proto" GrpcServices="Client" />
/// 3. 建立獨立的客戶端專案來使用
/// </summary>
public class TodoGrpcClientExample
{
    private readonly string _serverAddress;
    private readonly GrpcChannel _channel;
    private readonly Grpc.TodoService.TodoServiceClient _client;

    public TodoGrpcClientExample(string serverAddress = "http://localhost:5116")
    {
        _serverAddress = serverAddress;
        _channel = GrpcChannel.ForAddress(_serverAddress);
        _client = new Grpc.TodoService.TodoServiceClient(_channel);
    }

    /// <summary>
    /// 範例 1: Unary RPC - 取得所有 Todos
    /// </summary>
    public async Task GetAllTodosExample()
    {
        Console.WriteLine("=== 範例 1: Unary RPC - GetAllTodos ===");
        
        var request = new GetAllTodosRequest
        {
            PageSize = 10,
            PageNumber = 1
        };

        var response = await _client.GetAllTodosAsync(request);
        
        Console.WriteLine($"Total Todos: {response.TotalCount}");
        foreach (var todo in response.Todos)
        {
            Console.WriteLine($"  - [{todo.Id}] {todo.Title} (Due: {todo.DueBy}, Complete: {todo.IsComplete})");
        }
        Console.WriteLine();
    }

    /// <summary>
    /// 範例 2: Unary RPC - 建立新的 Todo
    /// </summary>
    public async Task CreateTodoExample()
    {
        Console.WriteLine("=== 範例 2: Unary RPC - CreateTodo ===");
        
        var request = new CreateTodoRequest
        {
            Title = "透過 gRPC 建立的任務",
            DueBy = "2025-11-20",
            IsComplete = false
        };

        var response = await _client.CreateTodoAsync(request);
        
        Console.WriteLine($"Success: {response.Success}");
        Console.WriteLine($"Message: {response.Message}");
        Console.WriteLine($"Created Todo: [{response.Todo.Id}] {response.Todo.Title}");
        Console.WriteLine();
    }

    /// <summary>
    /// 範例 3: Server Streaming RPC - 串流接收 Todos
    /// </summary>
    public async Task StreamTodosExample()
    {
        Console.WriteLine("=== 範例 3: Server Streaming RPC - StreamTodos ===");
        
        var request = new StreamTodosRequest
        {
            DelayMs = 500  // 每個項目間隔 500ms
        };

        using var call = _client.StreamTodos(request);
        
        Console.WriteLine("開始接收串流資料...");
        
        await foreach (var todo in call.ResponseStream.ReadAllAsync())
        {
            Console.WriteLine($"  收到: [{todo.Id}] {todo.Title}");
        }
        
        Console.WriteLine("串流接收完成");
        Console.WriteLine();
    }

    /// <summary>
    /// 範例 4: Client Streaming RPC - 批次建立 Todos
    /// </summary>
    public async Task BatchCreateTodosExample()
    {
        Console.WriteLine("=== 範例 4: Client Streaming RPC - BatchCreateTodos ===");
        
        using var call = _client.BatchCreateTodos();
        
        // 傳送多個建立請求
        var todosToCreate = new[]
        {
            new CreateTodoRequest { Title = "批次任務 1", DueBy = "2025-11-21", IsComplete = false },
            new CreateTodoRequest { Title = "批次任務 2", DueBy = "2025-11-22", IsComplete = false },
            new CreateTodoRequest { Title = "批次任務 3", DueBy = "2025-11-23", IsComplete = false },
            new CreateTodoRequest { Title = "批次任務 4", DueBy = "2025-11-24", IsComplete = false }
        };

        Console.WriteLine($"準備傳送 {todosToCreate.Length} 個建立請求...");
        
        foreach (var todoRequest in todosToCreate)
        {
            await call.RequestStream.WriteAsync(todoRequest);
            Console.WriteLine($"  已傳送: {todoRequest.Title}");
            await Task.Delay(200);  // 模擬延遲
        }

        // 完成傳送
        await call.RequestStream.CompleteAsync();

        // 接收回應
        var response = await call;
        
        Console.WriteLine($"\n批次建立完成:");
        Console.WriteLine($"  成功建立: {response.CreatedCount} 個 Todos");
        Console.WriteLine($"  訊息: {response.Message}");
        Console.WriteLine();
    }

    /// <summary>
    /// 範例 5: Bidirectional Streaming RPC - 雙向同步
    /// </summary>
    public async Task SyncTodosExample()
    {
        Console.WriteLine("=== 範例 5: Bidirectional Streaming RPC - SyncTodos ===");
        
        using var call = _client.SyncTodos();
        
        // 建立接收任務
        var receiveTask = Task.Run(async () =>
        {
            await foreach (var response in call.ResponseStream.ReadAllAsync())
            {
                Console.WriteLine($"  << 收到回應: {response.Action} - [{response.Todo?.Id}] {response.Todo?.Title} at {response.Timestamp}");
            }
        });

        // 傳送多個同步訊息
        var syncMessages = new[]
        {
            new TodoSyncMessage
            {
                Action = TodoSyncMessage.Types.SyncAction.Create,
                Todo = new TodoItem { Title = "雙向同步任務 1", DueBy = "2025-11-25", IsComplete = false },
                Timestamp = DateTime.UtcNow.ToString("o")
            },
            new TodoSyncMessage
            {
                Action = TodoSyncMessage.Types.SyncAction.Create,
                Todo = new TodoItem { Title = "雙向同步任務 2", DueBy = "2025-11-26", IsComplete = false },
                Timestamp = DateTime.UtcNow.ToString("o")
            },
            new TodoSyncMessage
            {
                Action = TodoSyncMessage.Types.SyncAction.Update,
                Todo = new TodoItem { Id = 1, Title = "更新的任務", DueBy = "2025-11-27", IsComplete = true },
                Timestamp = DateTime.UtcNow.ToString("o")
            }
        };

        Console.WriteLine("開始傳送同步訊息...");
        
        foreach (var message in syncMessages)
        {
            await call.RequestStream.WriteAsync(message);
            Console.WriteLine($"  >> 已傳送: {message.Action} - {message.Todo.Title}");
            await Task.Delay(500);
        }

        // 完成傳送
        await call.RequestStream.CompleteAsync();
        Console.WriteLine("傳送完成，等待接收...");

        // 等待接收完成
        await receiveTask;
        
        Console.WriteLine("雙向同步完成");
        Console.WriteLine();
    }

    /// <summary>
    /// 執行所有範例
    /// </summary>
    public async Task RunAllExamples()
    {
        try
        {
            Console.WriteLine($"連接到 gRPC 服務: {_serverAddress}");
            Console.WriteLine("=====================================\n");

            await GetAllTodosExample();
            await CreateTodoExample();
            await StreamTodosExample();
            await BatchCreateTodosExample();
            await SyncTodosExample();

            Console.WriteLine("=====================================");
            Console.WriteLine("所有範例執行完成！");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"錯誤: {ex.Message}");
        }
    }

    /// <summary>
    /// 釋放資源
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        await _channel.ShutdownAsync();
        _channel.Dispose();
    }
}

#endif  // 結束參考程式碼

