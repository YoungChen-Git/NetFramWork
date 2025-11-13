# gRPC 服務測試指南

## 前置準備

### 安裝 grpcurl（推薦）
```bash
# macOS
brew install grpcurl

# 或使用 go
go install github.com/fullstorydev/grpcurl/cmd/grpcurl@latest
```

### 啟用 gRPC Reflection (已在 Program.cs 中設定)
服務已自動包含 reflection，可以直接使用 grpcurl 探索。

---

## 服務資訊

**服務地址**: `localhost:5116`
**服務名稱**: `todos.TodoService`

---

## 測試指令

### 1. 列出所有服務
```bash
grpcurl -plaintext localhost:5116 list
```

### 2. 查看 TodoService 的所有方法
```bash
grpcurl -plaintext localhost:5116 list todos.TodoService
```

### 3. 查看特定方法的定義
```bash
grpcurl -plaintext localhost:5116 describe todos.TodoService.GetAllTodos
```

---

## Unary RPC 測試

### GetAllTodos - 取得所有 Todos
```bash
grpcurl -plaintext \
  -d '{"page_size": 10, "page_number": 1}' \
  localhost:5116 \
  todos.TodoService/GetAllTodos
```

### GetTodoById - 根據 ID 取得 Todo
```bash
grpcurl -plaintext \
  -d '{"id": 1}' \
  localhost:5116 \
  todos.TodoService/GetTodoById
```

### CreateTodo - 建立新的 Todo
```bash
grpcurl -plaintext \
  -d '{
    "title": "透過 grpcurl 建立的任務",
    "due_by": "2025-11-20",
    "is_complete": false
  }' \
  localhost:5116 \
  todos.TodoService/CreateTodo
```

### UpdateTodo - 更新 Todo
```bash
grpcurl -plaintext \
  -d '{
    "id": 1,
    "title": "已更新的任務",
    "due_by": "2025-11-21",
    "is_complete": true
  }' \
  localhost:5116 \
  todos.TodoService/UpdateTodo
```

### DeleteTodo - 刪除 Todo
```bash
grpcurl -plaintext \
  -d '{"id": 1}' \
  localhost:5116 \
  todos.TodoService/DeleteTodo
```

---

## Server Streaming RPC 測試

### StreamTodos - 串流接收所有 Todos
```bash
# 每個項目間隔 500ms
grpcurl -plaintext \
  -d '{"delay_ms": 500}' \
  localhost:5116 \
  todos.TodoService/StreamTodos
```

```bash
# 無延遲
grpcurl -plaintext \
  -d '{"delay_ms": 0}' \
  localhost:5116 \
  todos.TodoService/StreamTodos
```

---

## Client Streaming RPC 測試

### BatchCreateTodos - 批次建立 Todos
```bash
# 使用檔案輸入（建立 batch-todos.json）
grpcurl -plaintext \
  -d @ \
  localhost:5116 \
  todos.TodoService/BatchCreateTodos < batch-todos.json
```

**batch-todos.json 內容**:
```json
{"title": "批次任務 1", "due_by": "2025-11-21", "is_complete": false}
{"title": "批次任務 2", "due_by": "2025-11-22", "is_complete": false}
{"title": "批次任務 3", "due_by": "2025-11-23", "is_complete": false}
```

---

## Bidirectional Streaming RPC 測試

### SyncTodos - 雙向同步
```bash
# 使用檔案輸入（建立 sync-messages.json）
grpcurl -plaintext \
  -d @ \
  localhost:5116 \
  todos.TodoService/SyncTodos < sync-messages.json
```

**sync-messages.json 內容**:
```json
{"action": "CREATE", "todo": {"title": "新任務 1", "due_by": "2025-11-25"}, "timestamp": "2025-11-13T10:00:00Z"}
{"action": "CREATE", "todo": {"title": "新任務 2", "due_by": "2025-11-26"}, "timestamp": "2025-11-13T10:01:00Z"}
{"action": "UPDATE", "todo": {"id": 1, "title": "更新任務", "due_by": "2025-11-27", "is_complete": true}, "timestamp": "2025-11-13T10:02:00Z"}
{"action": "DELETE", "todo": {"id": 2}, "timestamp": "2025-11-13T10:03:00Z"}
```

---

## 使用 Postman 測試

1. 開啟 Postman
2. 選擇 "New" → "gRPC Request"
3. 輸入伺服器地址: `localhost:5116`
4. 選擇方法（例如 `todos.TodoService/GetAllTodos`）
5. 填寫請求資料並發送

---

## 使用 BloomRPC 測試

1. 下載並安裝 BloomRPC
2. Import proto 檔案: `Protos/todos.proto`
3. 設定地址: `localhost:5116`
4. 選擇方法並測試

---

## 效能測試

### 使用 ghz 進行負載測試
```bash
# 安裝 ghz
brew install ghz

# 測試 GetAllTodos
ghz --insecure \
  --proto=Protos/todos.proto \
  --call=todos.TodoService/GetAllTodos \
  -d '{"page_size": 10, "page_number": 1}' \
  -n 1000 \
  -c 10 \
  localhost:5116

# 參數說明:
# -n: 總請求數
# -c: 並發連接數
# --insecure: 使用非安全連接
```

---

## 常見問題

### Q1: 為什麼需要 `-plaintext`？
A: 因為我們使用的是未加密的 HTTP/2 連接。在生產環境應該使用 TLS。

### Q2: 如何啟用 gRPC Reflection？
A: 已在 Program.cs 中加入，grpcurl 會自動使用。

### Q3: 如何查看詳細的請求/回應？
A: 使用 `-v` 參數：
```bash
grpcurl -plaintext -v \
  -d '{"id": 1}' \
  localhost:5116 \
  todos.TodoService/GetTodoById
```

---

## 除錯技巧

### 1. 檢查服務是否正在執行
```bash
curl http://localhost:5116/grpc-info
```

### 2. 查看所有可用的訊息類型
```bash
grpcurl -plaintext localhost:5116 describe todos.TodoItem
```

### 3. 使用 JSON 格式化輸出
```bash
grpcurl -plaintext \
  -d '{}' \
  localhost:5116 \
  todos.TodoService/GetAllTodos | jq
```
