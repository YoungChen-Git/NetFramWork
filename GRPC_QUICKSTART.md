# gRPC 快速開始指南

## 🚀 服務已啟動

您的 gRPC 服務現在正在 `http://localhost:5116` 上執行！

## 📋 服務概覽

本專案實作了一個完整的 **Todo 管理 gRPC 服務**，展示了 gRPC 的四種通訊模式：

### 1. **Unary RPC** (一般請求/回應)
- `GetAllTodos` - 取得所有 Todos
- `GetTodoById` - 根據 ID 取得 Todo
- `CreateTodo` - 建立新 Todo
- `UpdateTodo` - 更新 Todo
- `DeleteTodo` - 刪除 Todo

### 2. **Server Streaming RPC** (伺服器串流)
- `StreamTodos` - 逐一串流傳送 Todos

### 3. **Client Streaming RPC** (客戶端串流)
- `BatchCreateTodos` - 批次接收並建立 Todos

### 4. **Bidirectional Streaming RPC** (雙向串流)
- `SyncTodos` - 即時雙向同步 Todos

## 🔧 快速測試

### 方法 1: 使用 HTTP 端點查看資訊
```bash
curl http://localhost:5116/grpc-info
```

### 方法 2: 使用 grpcurl (推薦)

#### 安裝 grpcurl
```bash
brew install grpcurl
```

#### 測試指令
```bash
# 1. 列出所有服務
grpcurl -plaintext localhost:5116 list

# 2. 取得所有 Todos (Unary RPC)
grpcurl -plaintext \
  -d '{"page_size": 10, "page_number": 1}' \
  localhost:5116 \
  todos.TodoService/GetAllTodos

# 3. 建立新 Todo (Unary RPC)
grpcurl -plaintext \
  -d '{"title": "測試 gRPC", "due_by": "2025-11-20", "is_complete": false}' \
  localhost:5116 \
  todos.TodoService/CreateTodo

# 4. 串流接收 Todos (Server Streaming)
grpcurl -plaintext \
  -d '{"delay_ms": 500}' \
  localhost:5116 \
  todos.TodoService/StreamTodos
```

## 📁 專案檔案說明

```
net10/
├── Protos/
│   └── todos.proto              # gRPC 服務定義檔（Protocol Buffers）
├── Services/
│   └── TodoGrpcService.cs       # gRPC 服務實作
├── GrpcClientExample.cs         # 客戶端範例程式碼（僅供參考）
├── GRPC_TESTING.md              # 完整測試指南
└── GRPC_QUICKSTART.md           # 本檔案
```

## 💡 核心概念

### Protocol Buffers (.proto 檔案)
定義服務介面和資料結構，是 gRPC 的核心。

```protobuf
service TodoService {
  rpc GetAllTodos (GetAllTodosRequest) returns (GetAllTodosResponse);
  rpc StreamTodos (StreamTodosRequest) returns (stream TodoItem);
  // ...更多方法
}
```

### 服務實作
繼承自動生成的 `TodoService.TodoServiceBase` 類別。

```csharp
public class TodoGrpcService : TodoService.TodoServiceBase
{
    public override Task<GetAllTodosResponse> GetAllTodos(
        GetAllTodosRequest request,
        ServerCallContext context)
    {
        // 實作邏輯
    }
}
```

## 🎯 四種 RPC 模式範例

### 1. Unary RPC - 簡單請求/回應
```bash
grpcurl -plaintext \
  -d '{"id": 1}' \
  localhost:5116 \
  todos.TodoService/GetTodoById
```

**回應**:
```json
{
  "todo": {
    "id": 1,
    "title": "學習 gRPC",
    "dueBy": "2025-11-15",
    "isComplete": false
  },
  "found": true
}
```

### 2. Server Streaming - 伺服器持續傳送
```bash
grpcurl -plaintext \
  -d '{"delay_ms": 1000}' \
  localhost:5116 \
  todos.TodoService/StreamTodos
```

**效果**: 每隔 1 秒收到一個 Todo，直到全部傳送完畢。

### 3. Client Streaming - 客戶端持續傳送
建立檔案 `batch.json`:
```json
{"title": "任務 1", "due_by": "2025-11-21"}
{"title": "任務 2", "due_by": "2025-11-22"}
{"title": "任務 3", "due_by": "2025-11-23"}
```

執行:
```bash
grpcurl -plaintext \
  -d @ \
  localhost:5116 \
  todos.TodoService/BatchCreateTodos < batch.json
```

### 4. Bidirectional Streaming - 雙向即時通訊
建立檔案 `sync.json`:
```json
{"action": "CREATE", "todo": {"title": "新任務"}, "timestamp": "2025-11-13T10:00:00Z"}
{"action": "UPDATE", "todo": {"id": 1, "title": "更新"}, "timestamp": "2025-11-13T10:01:00Z"}
```

執行:
```bash
grpcurl -plaintext \
  -d @ \
  localhost:5116 \
  todos.TodoService/SyncTodos < sync.json
```

## 🔍 進階功能

### 查看服務定義
```bash
# 查看所有方法
grpcurl -plaintext localhost:5116 list todos.TodoService

# 查看特定方法的簽名
grpcurl -plaintext localhost:5116 describe todos.TodoService.GetAllTodos

# 查看訊息結構
grpcurl -plaintext localhost:5116 describe todos.TodoItem
```

### 效能測試
使用 `ghz` 工具進行負載測試：

```bash
# 安裝 ghz
brew install ghz

# 執行測試
ghz --insecure \
  --proto=Protos/todos.proto \
  --call=todos.TodoService/GetAllTodos \
  -d '{"page_size": 10}' \
  -n 1000 \
  -c 50 \
  localhost:5116
```

## 📊 gRPC vs REST 比較

| 特性 | gRPC | REST |
|------|------|------|
| 協定 | HTTP/2 | HTTP/1.1 |
| 資料格式 | Protocol Buffers (二進位) | JSON (文字) |
| 效能 | 🟢 更快 | 🟡 較慢 |
| 串流支援 | 🟢 原生支援 | 🔴 需額外實作 |
| 瀏覽器支援 | 🟡 需 gRPC-Web | 🟢 原生支援 |
| 易用性 | 🟡 需學習 | 🟢 簡單直覺 |
| 適合場景 | 微服務、高效能 | 公開 API、Web |

## 🎓 學習資源

- [gRPC 官方文件](https://grpc.io/docs/)
- [Protocol Buffers 指南](https://protobuf.dev/)
- [ASP.NET Core gRPC](https://learn.microsoft.com/aspnet/core/grpc/)

## 🛠️ 實用工具

1. **grpcurl** - CLI 測試工具
2. **BloomRPC** - GUI 測試工具
3. **Postman** - 支援 gRPC
4. **ghz** - 效能測試工具

## 💬 常見問題

**Q: 為什麼使用 `-plaintext`？**
A: 因為我們使用未加密的 HTTP/2。生產環境應使用 TLS。

**Q: 如何啟用 TLS？**
A: 修改 `Program.cs` 配置 Kestrel 使用 HTTPS。

**Q: 客戶端如何呼叫？**
A: 參考 `GrpcClientExample.cs` 和 `GRPC_TESTING.md`。

## 🎉 下一步

1. 查看 `GRPC_TESTING.md` 了解完整測試指南
2. 使用 grpcurl 測試各種 RPC 模式
3. 查看 `Services/TodoGrpcService.cs` 了解實作細節
4. 修改 `Protos/todos.proto` 加入自己的服務

祝您使用愉快！🚀
