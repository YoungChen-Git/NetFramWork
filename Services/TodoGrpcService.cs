using Grpc.Core;
using net10.Grpc;

namespace net10.Services;

/// <summary>
/// gRPC Todo 服務實作
/// 展示四種 gRPC 通訊模式：
/// 1. Unary (一般請求/回應)
/// 2. Server Streaming (伺服器串流)
/// 3. Client Streaming (客戶端串流)
/// 4. Bidirectional Streaming (雙向串流)
/// </summary>
public class TodoGrpcService : TodoService.TodoServiceBase
{
    private readonly ILogger<TodoGrpcService> _logger;
    private static readonly List<TodoItem> _todos = new();
    private static int _nextId = 1;

    public TodoGrpcService(ILogger<TodoGrpcService> logger)
    {
        _logger = logger;
        
        // 初始化一些測試資料
        if (_todos.Count == 0)
        {
            _todos.AddRange(new[]
            {
                new TodoItem { Id = _nextId++, Title = "學習 gRPC", DueBy = "2025-11-15", IsComplete = false },
                new TodoItem { Id = _nextId++, Title = "實作 PipeReader/PipeWriter", DueBy = "2025-11-16", IsComplete = true },
                new TodoItem { Id = _nextId++, Title = "測試效能比較", DueBy = "2025-11-17", IsComplete = false }
            });
        }
    }

    /// <summary>
    /// Unary RPC: 取得所有 Todos
    /// </summary>
    public override Task<GetAllTodosResponse> GetAllTodos(
        GetAllTodosRequest request,
        ServerCallContext context)
    {
        _logger.LogInformation("gRPC: GetAllTodos called");

        var response = new GetAllTodosResponse
        {
            TotalCount = _todos.Count
        };
        
        response.Todos.AddRange(_todos);

        return Task.FromResult(response);
    }

    /// <summary>
    /// Unary RPC: 根據 ID 取得 Todo
    /// </summary>
    public override Task<GetTodoByIdResponse> GetTodoById(
        GetTodoByIdRequest request,
        ServerCallContext context)
    {
        _logger.LogInformation("gRPC: GetTodoById called with ID: {Id}", request.Id);

        var todo = _todos.FirstOrDefault(t => t.Id == request.Id);
        
        var response = new GetTodoByIdResponse
        {
            Found = todo != null
        };

        if (todo != null)
        {
            response.Todo = todo;
        }

        return Task.FromResult(response);
    }

    /// <summary>
    /// Unary RPC: 建立新的 Todo
    /// </summary>
    public override Task<CreateTodoResponse> CreateTodo(
        CreateTodoRequest request,
        ServerCallContext context)
    {
        _logger.LogInformation("gRPC: CreateTodo called - Title: {Title}", request.Title);

        var newTodo = new TodoItem
        {
            Id = _nextId++,
            Title = request.Title,
            DueBy = request.DueBy,
            IsComplete = request.IsComplete
        };

        _todos.Add(newTodo);

        return Task.FromResult(new CreateTodoResponse
        {
            Todo = newTodo,
            Success = true,
            Message = $"Todo '{newTodo.Title}' created successfully with ID: {newTodo.Id}"
        });
    }

    /// <summary>
    /// Unary RPC: 更新 Todo
    /// </summary>
    public override Task<UpdateTodoResponse> UpdateTodo(
        UpdateTodoRequest request,
        ServerCallContext context)
    {
        _logger.LogInformation("gRPC: UpdateTodo called - ID: {Id}", request.Id);

        var todo = _todos.FirstOrDefault(t => t.Id == request.Id);
        
        if (todo == null)
        {
            return Task.FromResult(new UpdateTodoResponse
            {
                Success = false,
                Message = $"Todo with ID {request.Id} not found"
            });
        }

        todo.Title = request.Title;
        todo.DueBy = request.DueBy;
        todo.IsComplete = request.IsComplete;

        return Task.FromResult(new UpdateTodoResponse
        {
            Todo = todo,
            Success = true,
            Message = $"Todo ID {request.Id} updated successfully"
        });
    }

    /// <summary>
    /// Unary RPC: 刪除 Todo
    /// </summary>
    public override Task<DeleteTodoResponse> DeleteTodo(
        DeleteTodoRequest request,
        ServerCallContext context)
    {
        _logger.LogInformation("gRPC: DeleteTodo called - ID: {Id}", request.Id);

        var todo = _todos.FirstOrDefault(t => t.Id == request.Id);
        
        if (todo == null)
        {
            return Task.FromResult(new DeleteTodoResponse
            {
                Success = false,
                Message = $"Todo with ID {request.Id} not found"
            });
        }

        _todos.Remove(todo);

        return Task.FromResult(new DeleteTodoResponse
        {
            Success = true,
            Message = $"Todo ID {request.Id} deleted successfully"
        });
    }

    /// <summary>
    /// Server Streaming RPC: 串流傳送所有 Todos
    /// 展示如何使用 Server Streaming 逐一傳送資料
    /// </summary>
    public override async Task StreamTodos(
        StreamTodosRequest request,
        IServerStreamWriter<TodoItem> responseStream,
        ServerCallContext context)
    {
        _logger.LogInformation("gRPC: StreamTodos called - Delay: {DelayMs}ms", request.DelayMs);

        foreach (var todo in _todos)
        {
            // 檢查客戶端是否取消請求
            if (context.CancellationToken.IsCancellationRequested)
            {
                _logger.LogInformation("gRPC: StreamTodos cancelled by client");
                break;
            }

            // 串流傳送每個 Todo
            await responseStream.WriteAsync(todo);
            
            _logger.LogInformation("gRPC: Streamed Todo ID: {Id}", todo.Id);

            // 模擬延遲（展示串流效果）
            if (request.DelayMs > 0)
            {
                await Task.Delay(request.DelayMs);
            }
        }

        _logger.LogInformation("gRPC: StreamTodos completed");
    }

    /// <summary>
    /// Client Streaming RPC: 批次接收並建立 Todos
    /// 展示如何使用 Client Streaming 接收多個請求
    /// </summary>
    public override async Task<BatchCreateTodosResponse> BatchCreateTodos(
        IAsyncStreamReader<CreateTodoRequest> requestStream,
        ServerCallContext context)
    {
        _logger.LogInformation("gRPC: BatchCreateTodos started");

        var createdTodos = new List<TodoItem>();

        // 持續讀取客戶端傳送的 Todos
        await foreach (var request in requestStream.ReadAllAsync())
        {
            var newTodo = new TodoItem
            {
                Id = _nextId++,
                Title = request.Title,
                DueBy = request.DueBy,
                IsComplete = request.IsComplete
            };

            _todos.Add(newTodo);
            createdTodos.Add(newTodo);

            _logger.LogInformation("gRPC: Created Todo ID: {Id} - {Title}", newTodo.Id, newTodo.Title);
        }

        var response = new BatchCreateTodosResponse
        {
            CreatedCount = createdTodos.Count,
            Message = $"Successfully created {createdTodos.Count} todos"
        };
        
        response.Todos.AddRange(createdTodos);

        _logger.LogInformation("gRPC: BatchCreateTodos completed - Created: {Count}", createdTodos.Count);

        return response;
    }

    /// <summary>
    /// Bidirectional Streaming RPC: 雙向即時同步 Todos
    /// 展示如何使用雙向串流進行即時通訊
    /// </summary>
    public override async Task SyncTodos(
        IAsyncStreamReader<TodoSyncMessage> requestStream,
        IServerStreamWriter<TodoSyncMessage> responseStream,
        ServerCallContext context)
    {
        _logger.LogInformation("gRPC: SyncTodos started (Bidirectional Streaming)");

        try
        {
            // 持續讀取客戶端傳送的同步訊息
            await foreach (var syncMessage in requestStream.ReadAllAsync())
            {
                _logger.LogInformation(
                    "gRPC: Received sync message - Action: {Action}, TodoId: {Id}",
                    syncMessage.Action,
                    syncMessage.Todo?.Id);

                TodoSyncMessage responseMessage;

                switch (syncMessage.Action)
                {
                    case TodoSyncMessage.Types.SyncAction.Create:
                        var newTodo = new TodoItem
                        {
                            Id = _nextId++,
                            Title = syncMessage.Todo.Title,
                            DueBy = syncMessage.Todo.DueBy,
                            IsComplete = syncMessage.Todo.IsComplete
                        };
                        _todos.Add(newTodo);
                        
                        responseMessage = new TodoSyncMessage
                        {
                            Action = TodoSyncMessage.Types.SyncAction.Create,
                            Todo = newTodo,
                            Timestamp = DateTime.UtcNow.ToString("o")
                        };
                        break;

                    case TodoSyncMessage.Types.SyncAction.Update:
                        var todoToUpdate = _todos.FirstOrDefault(t => t.Id == syncMessage.Todo.Id);
                        if (todoToUpdate != null)
                        {
                            todoToUpdate.Title = syncMessage.Todo.Title;
                            todoToUpdate.DueBy = syncMessage.Todo.DueBy;
                            todoToUpdate.IsComplete = syncMessage.Todo.IsComplete;
                        }
                        
                        responseMessage = new TodoSyncMessage
                        {
                            Action = TodoSyncMessage.Types.SyncAction.Update,
                            Todo = todoToUpdate ?? syncMessage.Todo,
                            Timestamp = DateTime.UtcNow.ToString("o")
                        };
                        break;

                    case TodoSyncMessage.Types.SyncAction.Delete:
                        var todoToDelete = _todos.FirstOrDefault(t => t.Id == syncMessage.Todo.Id);
                        if (todoToDelete != null)
                        {
                            _todos.Remove(todoToDelete);
                        }
                        
                        responseMessage = new TodoSyncMessage
                        {
                            Action = TodoSyncMessage.Types.SyncAction.Delete,
                            Todo = syncMessage.Todo,
                            Timestamp = DateTime.UtcNow.ToString("o")
                        };
                        break;

                    default:
                        continue;
                }

                // 立即回應給客戶端
                await responseStream.WriteAsync(responseMessage);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "gRPC: Error in SyncTodos");
        }

        _logger.LogInformation("gRPC: SyncTodos completed");
    }
}
