USE CoopCore;
GO
-- Datos de la resolución y del desembolso
IF COL_LENGTH('Credito', 'AprobadoPorId') IS NULL
    ALTER TABLE Credito ADD
        AprobadoPorId        INT NULL CONSTRAINT FK_Credito_AprobadoPor REFERENCES Usuario(UsuarioId),
        FechaResolucion      DATETIME2 NULL,
        ComentarioResolucion NVARCHAR(300) NULL,
        CuentaDesembolsoId   INT NULL CONSTRAINT FK_Credito_CuentaDesembolso REFERENCES CuentaAhorro(CuentaId);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Credito_Asociado_Estado')
    CREATE INDEX IX_Credito_Asociado_Estado ON Credito(AsociadoId, Estado);
GO