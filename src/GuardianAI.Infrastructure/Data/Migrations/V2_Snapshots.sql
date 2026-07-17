-- GuardianAI Database Migration V2_Snapshots
-- 引入快照系统：Snapshots + SnapshotFiles，废弃 FileInfo
-- 注意：FileInfo 数据迁移与 DROP 由 DatabaseInitializer 在 C# 代码中执行（事务包裹，确保顺序）

-- ============================================
-- 1. Snapshots 表
--    不使用 AUTOINCREMENT：SQLite 的 AUTOINCREMENT 会把显式插入的 0 当 NULL 触发自动分配，
--    无法存工作区 Id=0。用纯 INTEGER PRIMARY KEY 即可支持显式 Id=0。
-- ============================================
CREATE TABLE IF NOT EXISTS Snapshots (
    Id          INTEGER PRIMARY KEY,
    Name        TEXT NOT NULL,
    Description TEXT,
    ScanPath    TEXT NOT NULL DEFAULT '',
    IsBaseline  INTEGER NOT NULL DEFAULT 0,
    IsWorkspace INTEGER NOT NULL DEFAULT 0,
    CreatedAt   TEXT NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_snapshots_createdat ON Snapshots(CreatedAt DESC);
CREATE INDEX IF NOT EXISTS idx_snapshots_baseline ON Snapshots(IsBaseline) WHERE IsBaseline = 1;

-- ============================================
-- 2. SnapshotFiles 表
--    UNIQUE(SnapshotId, FilePath) 防止同快照内重复路径
--    FOREIGN KEY ON DELETE CASCADE：删除快照时自动清理其文件记录
-- ============================================
CREATE TABLE IF NOT EXISTS SnapshotFiles (
    Id          INTEGER PRIMARY KEY AUTOINCREMENT,
    SnapshotId  INTEGER NOT NULL,
    FilePath    TEXT NOT NULL,
    Sha256      TEXT NOT NULL,
    Md5         TEXT NOT NULL,
    FileSize    INTEGER NOT NULL,
    CapturedAt  TEXT NOT NULL,
    FOREIGN KEY (SnapshotId) REFERENCES Snapshots(Id) ON DELETE CASCADE,
    UNIQUE (SnapshotId, FilePath)
);

-- 改名检测的核心聚合索引
CREATE INDEX IF NOT EXISTS idx_snapshotfiles_snapshot_sha ON SnapshotFiles(SnapshotId, Sha256);
CREATE INDEX IF NOT EXISTS idx_snapshotfiles_sha          ON SnapshotFiles(Sha256);
CREATE INDEX IF NOT EXISTS idx_snapshotfiles_snapshot     ON SnapshotFiles(SnapshotId);
CREATE INDEX IF NOT EXISTS idx_snapshotfiles_path         ON SnapshotFiles(FilePath);

-- ============================================
-- 3. 种子工作区快照（Id=0）
--    INSERT OR IGNORE 保证幂等：首次执行插入，后续重启跳过
-- ============================================
INSERT OR IGNORE INTO Snapshots (Id, Name, Description, ScanPath, IsBaseline, IsWorkspace, CreatedAt)
VALUES (0, 'Workspace', '当前扫描工作区（瞬时数据，每次扫描前清空）', '', 0, 1, '1970-01-01T00:00:00Z');

-- ============================================
-- 4. 工作区保护触发器：阻止删除 Id=0 的工作区快照
-- ============================================
CREATE TRIGGER IF NOT EXISTS prevent_delete_workspace
BEFORE DELETE ON Snapshots
WHEN OLD.Id = 0
BEGIN
    SELECT RAISE(ABORT, 'Cannot delete workspace snapshot (Id=0)');
END;

-- ============================================
-- 5. 旧 FileInfo 表的迁移与 DROP 由 DatabaseInitializer 在 C# 代码中执行
--    （顺序：V2 建表 → MigrateFileInfoToWorkspace → DROP TABLE FileInfo）
-- ============================================
