# REST API vs gRPC 效能比較指南

## 🎯 概述

本專案提供了一個完整的 REST API 與 gRPC 效能比較工具，可以測量：
- ⏱️ **執行時間** - 序列化速度比較
- 💾 **記憶體使用** - 記憶體分配與垃圾回收
- 📦 **Payload 大小** - 傳輸資料量比較

## 🚀 快速測試

### 使用 HTTP 請求測試

```bash
# 測試 1000 筆資料
curl http://localhost:5116/api-comparison/1000

# 測試 5000 筆資料
curl http://localhost:5116/api-comparison/5000

# 測試 10000 筆資料
curl http://localhost:5116/api-comparison/10000
```

### 使用 VS Code REST Client

打開 `PipeExamples.http` 檔案，找到範例 6 的測試：

```http
### 範例 6: REST API vs gRPC 效能比較
GET http://localhost:5116/api-comparison/1000
```

## 📊 測試結果範例

### 請求
```http
GET /api-comparison/5000
```

### 回應
```json
{
  "message": "REST API vs gRPC 效能比較",
  "itemCount": 5000,
  "restApiMs": 25,
  "grpcMs": 18,
  "timeImprovement": "28.00%",
  "restMemoryBytes": 1048576,
  "grpcMemoryBytes": 786432,
  "memoryImprovement": "25.00%",
  "restPayloadBytes": 524288,
  "grpcPayloadBytes": 262144,
  "payloadImprovement": "50.00%",
  "restGCStats": {
    "gen0Collections": 1,
    "gen1Collections": 0,
    "gen2Collections": 0
  },
  "grpcGCStats": {
    "gen0Collections": 0,
    "gen1Collections": 0,
    "gen2Collections": 0
  }
}
```

## 📈 測試項目說明

### 1. 執行時間 (Time)
- **REST API (JSON)**: 使用 `JsonSerializer.SerializeToUtf8Bytes`
- **gRPC (Protobuf)**: 使用 Protocol Buffers 序列化
- **比較指標**: `timeImprovement` - gRPC 相對於 REST 的速度提升百分比

### 2. 記憶體使用 (Memory)
- **測量方式**: 使用 `GC.GetTotalMemory()` 測量序列化前後的記憶體差異
- **包含內容**: 
  - 序列化過程中的記憶體分配
  - 臨時緩衝區
  - 物件建立
- **比較指標**: `memoryImprovement` - gRPC 相對於 REST 的記憶體節省百分比

### 3. Payload 大小 (Payload Size)
- **REST API**: JSON 格式的位元組大小
- **gRPC**: Protocol Buffers 二進位格式的位元組大小
- **比較指標**: `payloadImprovement` - gRPC 相對於 REST 的資料量減少百分比
- **重要性**: 影響網路傳輸時間和頻寬消耗

### 4. 垃圾回收統計 (GC Stats)
- **Gen 0**: 短期物件的回收次數
- **Gen 1**: 中期物件的回收次數
- **Gen 2**: 長期物件的回收次數
- **意義**: GC 次數越少，效能越好

## 🔬 技術實作細節

### REST API 測試流程

```csharp
// 1. 強制 GC 清理環境
GC.Collect();
GC.WaitForPendingFinalizers();
GC.Collect();

// 2. 記錄起始狀態
var memoryBefore = GC.GetTotalMemory(false);
var gen0Before = GC.CollectionCount(0);

// 3. 執行 JSON 序列化
var stopwatch = Stopwatch.StartNew();
var jsonBytes = JsonSerializer.SerializeToUtf8Bytes(data, context);
stopwatch.Stop();

// 4. 記錄結束狀態
var memoryAfter = GC.GetTotalMemory(false);
var memoryUsed = memoryAfter - memoryBefore;
var payloadSize = jsonBytes.Length;
```

### gRPC 測試流程

```csharp
// 1. 轉換為 Protocol Buffers 訊息
var grpcResponse = new GetAllTodosResponse();
foreach (var todo in data)
{
    grpcResponse.Todos.Add(new TodoItem 
    {
        Id = todo.Id,
        Title = todo.Title,
        DueBy = todo.DueBy?.ToString(),
        IsComplete = todo.IsComplete
    });
}

// 2. 序列化為二進位格式
var stopwatch = Stopwatch.StartNew();
using var stream = new MemoryStream();
using var codedOutput = new CodedOutputStream(stream);
grpcResponse.WriteTo(codedOutput);
codedOutput.Flush();
stopwatch.Stop();

var payloadSize = (int)stream.Length;
```

## 📊 預期效能差異

基於典型的測試結果：

| 指標 | REST API (JSON) | gRPC (Protobuf) | gRPC 優勢 |
|------|-----------------|-----------------|-----------|
| **序列化時間** | 基準 | 10-30% 更快 | ⚡ 更快 |
| **記憶體使用** | 基準 | 15-30% 更少 | 💾 更省 |
| **Payload 大小** | 基準 | 30-60% 更小 | 📦 更小 |
| **GC 壓力** | 較高 | 較低 | 🗑️ 更少 |

### 為什麼 gRPC 更快？

1. **二進位格式**: Protocol Buffers 是緊湊的二進位格式，不像 JSON 是文字格式
2. **無需解析**: 不需要解析文字（引號、逗號、空格等）
3. **強型別**: 欄位類型和順序都是預先定義的
4. **壓縮**: 數字使用 varint 編碼，可變長度整數

### 為什麼 Payload 更小？

```json
// JSON 格式 (REST API)
{
  "id": 12345,
  "title": "Task 12345",
  "dueBy": "2025-11-15",
  "isComplete": false
}
```

```
// Protocol Buffers 格式 (gRPC) - 二進位
[08 B9 60 12 0A 54 61 73 6B ...]
```

差異：
- JSON 需要欄位名稱（`"id":`, `"title":` 等）
- JSON 使用文字表示數字和布林值
- Protocol Buffers 使用欄位編號（1, 2, 3...）
- Protocol Buffers 使用 varint 壓縮數字

## 🎯 測試建議

### 小資料量 (< 100 筆)
- 差異可能不明顯
- REST API 較簡單，可能更適合

### 中等資料量 (100-1000 筆)
- gRPC 開始顯現優勢
- Payload 大小差異明顯

### 大資料量 (> 1000 筆)
- gRPC 優勢顯著
- 時間、記憶體、Payload 都有明顯改善

### 極大資料量 (> 10000 筆)
- gRPC 優勢最大化
- 建議搭配串流 RPC 使用

## 💡 實際應用建議

### 選擇 REST API 的情況
- ✅ 公開 API（瀏覽器可直接存取）
- ✅ 簡單的 CRUD 操作
- ✅ 需要人類可讀的格式
- ✅ 小資料量
- ✅ 快速原型開發

### 選擇 gRPC 的情況
- ✅ 微服務內部通訊
- ✅ 高效能需求
- ✅ 大量資料傳輸
- ✅ 需要串流功能
- ✅ 行動應用後端（節省流量）
- ✅ 即時通訊

### 混合使用策略
```
客戶端 (瀏覽器/App)
    ↓ REST API (公開介面)
API Gateway
    ↓ gRPC (內部高效能)
微服務群組
```

## 🔍 除錯與監控

### 查看 Console 輸出

測試時，Console 會顯示詳細資訊：

```
準備進行 REST API vs gRPC 效能比較 (5000 筆資料)...
=========================================
REST API (JSON) 效能:
  - 執行時間: 25 ms
  - 記憶體使用: 1024.00 KB (1,048,576 bytes)
  - Payload 大小: 512.00 KB (524,288 bytes)
  - GC 次數: Gen0=1, Gen1=0, Gen2=0
gRPC (Protocol Buffers) 效能:
  - 執行時間: 18 ms
  - 記憶體使用: 768.00 KB (786,432 bytes)
  - Payload 大小: 256.00 KB (262,144 bytes)
  - GC 次數: Gen0=0, Gen1=0, Gen2=0
=========================================
gRPC 相對於 REST API 的改善:
  時間: 28.00%
  記憶體: 25.00%
  Payload 大小: 50.00%
=========================================
```

## 📚 延伸閱讀

- [Protocol Buffers 官方文件](https://protobuf.dev/)
- [gRPC 效能最佳實踐](https://grpc.io/docs/guides/performance/)
- [JSON vs Protobuf 比較](https://auth0.com/blog/beating-json-performance-with-protobuf/)

## 🎓 實驗建議

1. **測試不同資料量**: 從 100 到 100,000 筆
2. **觀察記憶體趨勢**: 資料量增加時的記憶體使用變化
3. **比較 GC 壓力**: 大資料量時 GC 的觸發次數
4. **網路傳輸模擬**: Payload 大小對實際網路傳輸的影響

祝測試愉快！🚀
