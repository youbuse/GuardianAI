-- GuardianAI Database Migration V3_IndexOptimizations
-- 添加时序查询优化索引，支持随机文件名检测器和时间衰减过滤

CREATE INDEX IF NOT EXISTS IX_SnapshotFiles_Sha256_CapturedAt
ON SnapshotFiles(Sha256, CapturedAt DESC);

CREATE INDEX IF NOT EXISTS IX_SnapshotFiles_CapturedAt
ON SnapshotFiles(CapturedAt DESC);