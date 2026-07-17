-- GuardianAI Database Migration V1_Initial
-- 创建文件信息表

CREATE TABLE IF NOT EXISTS FileInfo (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    FilePath TEXT NOT NULL,
    Sha256 TEXT NOT NULL UNIQUE,
    Md5 TEXT NOT NULL,
    FileSize INTEGER NOT NULL,
    CreatedAt TEXT NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_fileinfo_sha256 ON FileInfo(Sha256);
CREATE INDEX IF NOT EXISTS idx_fileinfo_createdat ON FileInfo(CreatedAt DESC);
