using Xunit;

namespace GuardianAI.Tests.Integration;

/// <summary>
/// 将所有依赖数据库的测试类归入同一 Collection，强制串行运行。
/// 原因：Serilog 的 Log.Logger 是全局静态，并行测试类会互相覆盖，
/// 导致 Dispose 时 CloseAndFlush 关闭的不是当前测试的 logger，日志文件锁定无法释放。
/// </summary>
[CollectionDefinition("Database")]
public class DatabaseCollection { }
