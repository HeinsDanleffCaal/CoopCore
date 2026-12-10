/* =====================================================================
   CoopCore - Sistema para cooperativa de ahorro y crédito (proyecto de portafolio)
   Paso 1: Base de datos en SQL Server
   Ejecutar completo en SQL Server Management Studio o Azure Data Studio.
   ===================================================================== */

IF DB_ID('CoopCore') IS NULL
    CREATE DATABASE CoopCore;
GO
USE CoopCore;
GO

/* ---------- 1. Catálogos y seguridad ---------- */

CREATE TABLE Agencia (
    AgenciaId     INT IDENTITY(1,1) PRIMARY KEY,
    Nombre        NVARCHAR(100) NOT NULL,
    Municipio     NVARCHAR(100) NOT NULL,
    Departamento  NVARCHAR(100) NOT NULL,
    Activa        BIT NOT NULL DEFAULT 1
);

CREATE TABLE Rol (
    RolId   INT IDENTITY(1,1) PRIMARY KEY,
    Nombre  NVARCHAR(50) NOT NULL UNIQUE      -- Administrador, Cajero, AsesorCreditos
);

CREATE TABLE Usuario (
    UsuarioId      INT IDENTITY(1,1) PRIMARY KEY,
    NombreUsuario  NVARCHAR(50)  NOT NULL UNIQUE,
    NombreCompleto NVARCHAR(150) NOT NULL,
    PasswordHash   NVARCHAR(255) NOT NULL,     -- se guarda el hash (BCrypt), nunca la contraseña
    RolId          INT NOT NULL REFERENCES Rol(RolId),
    AgenciaId      INT NOT NULL REFERENCES Agencia(AgenciaId),
    Activo         BIT NOT NULL DEFAULT 1,
    FechaCreacion  DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);

/* ---------- 2. Asociados ---------- */

CREATE TABLE Asociado (
    AsociadoId      INT IDENTITY(1,1) PRIMARY KEY,
    CodigoAsociado  AS ('ASO-' + RIGHT('000000' + CAST(AsociadoId AS VARCHAR(6)), 6)) PERSISTED,
    DPI             CHAR(13) NOT NULL UNIQUE
                    CHECK (DPI NOT LIKE '%[^0-9]%'),          -- solo 13 dígitos
    Nombres         NVARCHAR(100) NOT NULL,
    Apellidos       NVARCHAR(100) NOT NULL,
    FechaNacimiento DATE NOT NULL,
    Telefono        VARCHAR(8) NULL,
    Direccion       NVARCHAR(200) NULL,
    IngresoMensual  DECIMAL(12,2) NOT NULL DEFAULT 0 CHECK (IngresoMensual >= 0),
    AgenciaId       INT NOT NULL REFERENCES Agencia(AgenciaId),
    Estado          VARCHAR(10) NOT NULL DEFAULT 'ACTIVO'
                    CHECK (Estado IN ('ACTIVO','INACTIVO')),
    FechaAfiliacion DATE NOT NULL DEFAULT CAST(GETDATE() AS DATE)
);

/* ---------- 3. Cuentas de ahorro ---------- */

CREATE TABLE TipoCuenta (
    TipoCuentaId  INT IDENTITY(1,1) PRIMARY KEY,
    Nombre        NVARCHAR(50) NOT NULL,          -- Ahorro corriente, Ahorro programado, Plazo fijo
    TasaInteres   DECIMAL(5,2) NOT NULL,          -- % anual
    MontoMinimo   DECIMAL(12,2) NOT NULL DEFAULT 0
);

CREATE TABLE CuentaAhorro (
    CuentaId      INT IDENTITY(1,1) PRIMARY KEY,
    NumeroCuenta  AS ('AH-' + RIGHT('00000000' + CAST(CuentaId AS VARCHAR(8)), 8)) PERSISTED,
    AsociadoId    INT NOT NULL REFERENCES Asociado(AsociadoId),
    TipoCuentaId  INT NOT NULL REFERENCES TipoCuenta(TipoCuentaId),
    Saldo         DECIMAL(14,2) NOT NULL DEFAULT 0 CHECK (Saldo >= 0),
    Estado        VARCHAR(10) NOT NULL DEFAULT 'ACTIVA'
                  CHECK (Estado IN ('ACTIVA','BLOQUEADA','CERRADA')),
    FechaApertura DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);

CREATE TABLE MovimientoCuenta (
    MovimientoId   BIGINT IDENTITY(1,1) PRIMARY KEY,
    CuentaId       INT NOT NULL REFERENCES CuentaAhorro(CuentaId),
    Tipo           VARCHAR(10) NOT NULL CHECK (Tipo IN ('DEPOSITO','RETIRO','INTERES')),
    Monto          DECIMAL(14,2) NOT NULL CHECK (Monto > 0),
    SaldoAnterior  DECIMAL(14,2) NOT NULL,
    SaldoNuevo     DECIMAL(14,2) NOT NULL,
    UsuarioId      INT NOT NULL REFERENCES Usuario(UsuarioId),
    Fecha          DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    Descripcion    NVARCHAR(200) NULL
);
CREATE INDEX IX_Movimiento_Cuenta_Fecha ON MovimientoCuenta(CuentaId, Fecha);

/* ---------- 4. Créditos ---------- */

CREATE TABLE TipoCredito (
    TipoCreditoId INT IDENTITY(1,1) PRIMARY KEY,
    Nombre        NVARCHAR(50) NOT NULL,          -- Consumo, Agrícola, Vivienda, Microempresa
    TasaInteres   DECIMAL(5,2) NOT NULL,          -- % anual
    PlazoMaxMeses INT NOT NULL,
    MontoMaximo   DECIMAL(14,2) NOT NULL
);

CREATE TABLE Credito (
    CreditoId        INT IDENTITY(1,1) PRIMARY KEY,
    NumeroCredito    AS ('CR-' + RIGHT('00000000' + CAST(CreditoId AS VARCHAR(8)), 8)) PERSISTED,
    AsociadoId       INT NOT NULL REFERENCES Asociado(AsociadoId),
    TipoCreditoId    INT NOT NULL REFERENCES TipoCredito(TipoCreditoId),
    MontoSolicitado  DECIMAL(14,2) NOT NULL CHECK (MontoSolicitado > 0),
    PlazoMeses       INT NOT NULL CHECK (PlazoMeses > 0),
    TasaInteres      DECIMAL(5,2) NOT NULL,       -- se copia del tipo al momento de solicitar
    CuotaMensual     DECIMAL(14,2) NULL,
    SaldoCapital     DECIMAL(14,2) NOT NULL DEFAULT 0,
    Estado           VARCHAR(12) NOT NULL DEFAULT 'SOLICITADO'
                     CHECK (Estado IN ('SOLICITADO','APROBADO','RECHAZADO','DESEMBOLSADO','CANCELADO')),
    Destino          NVARCHAR(200) NULL,
    AsesorId         INT NOT NULL REFERENCES Usuario(UsuarioId),
    FechaSolicitud   DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    FechaDesembolso  DATE NULL
);

CREATE TABLE CuotaCredito (               -- plan de pagos
    CuotaId          INT IDENTITY(1,1) PRIMARY KEY,
    CreditoId        INT NOT NULL REFERENCES Credito(CreditoId),
    NumeroCuota      INT NOT NULL,
    FechaVencimiento DATE NOT NULL,
    Capital          DECIMAL(14,2) NOT NULL,
    Interes          DECIMAL(14,2) NOT NULL,
    TotalCuota       AS (Capital + Interes) PERSISTED,
    SaldoDespues     DECIMAL(14,2) NOT NULL,
    Pagada           BIT NOT NULL DEFAULT 0,
    FechaPago        DATETIME2 NULL,
    CONSTRAINT UQ_Cuota UNIQUE (CreditoId, NumeroCuota)
);

/* ---------- 5. Remesas ---------- */

CREATE TABLE Remesa (
    RemesaId          INT IDENTITY(1,1) PRIMARY KEY,
    CodigoRemesa      VARCHAR(20) NOT NULL UNIQUE,      -- código que trae el beneficiario
    Remitente         NVARCHAR(150) NOT NULL,
    PaisOrigen        NVARCHAR(60) NOT NULL,
    BeneficiarioDPI   CHAR(13) NOT NULL CHECK (BeneficiarioDPI NOT LIKE '%[^0-9]%'),
    BeneficiarioNombre NVARCHAR(150) NOT NULL,
    MontoUSD          DECIMAL(12,2) NOT NULL CHECK (MontoUSD > 0),
    TipoCambio        DECIMAL(8,4) NOT NULL,
    MontoGTQ          AS (CAST(MontoUSD * TipoCambio AS DECIMAL(14,2))) PERSISTED,
    Estado            VARCHAR(10) NOT NULL DEFAULT 'PENDIENTE'
                      CHECK (Estado IN ('PENDIENTE','PAGADA','ANULADA')),
    UsuarioPagoId     INT NULL REFERENCES Usuario(UsuarioId),
    FechaRecepcion    DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    FechaPago         DATETIME2 NULL
);

/* ---------- 6. Bitácora (auditoría) ---------- */

CREATE TABLE Bitacora (
    BitacoraId  BIGINT IDENTITY(1,1) PRIMARY KEY,
    UsuarioId   INT NULL REFERENCES Usuario(UsuarioId),
    Accion      NVARCHAR(100) NOT NULL,
    Detalle     NVARCHAR(500) NULL,
    Fecha       DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);
GO

/* =====================================================================
   Procedimiento: depósito o retiro con transacción
   Garantiza que el saldo y el movimiento se guarden juntos o no se guarde nada.
   ===================================================================== */
CREATE OR ALTER PROCEDURE sp_RegistrarMovimiento
    @CuentaId    INT,
    @Tipo        VARCHAR(10),      -- 'DEPOSITO' o 'RETIRO'
    @Monto       DECIMAL(14,2),
    @UsuarioId   INT,
    @Descripcion NVARCHAR(200) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @Tipo NOT IN ('DEPOSITO','RETIRO')
        THROW 50001, 'Tipo de movimiento no válido.', 1;
    IF @Monto <= 0
        THROW 50002, 'El monto debe ser mayor que cero.', 1;

    BEGIN TRANSACTION;

        DECLARE @SaldoAnterior DECIMAL(14,2), @Estado VARCHAR(10);

        -- UPDLOCK evita que dos cajeros modifiquen la misma cuenta al mismo tiempo
        SELECT @SaldoAnterior = Saldo, @Estado = Estado
        FROM CuentaAhorro WITH (UPDLOCK, ROWLOCK)
        WHERE CuentaId = @CuentaId;

        IF @SaldoAnterior IS NULL
            THROW 50003, 'La cuenta no existe.', 1;
        IF @Estado <> 'ACTIVA'
            THROW 50004, 'La cuenta no está activa.', 1;
        IF @Tipo = 'RETIRO' AND @Monto > @SaldoAnterior
            THROW 50005, 'Saldo insuficiente.', 1;

        DECLARE @SaldoNuevo DECIMAL(14,2) =
            CASE WHEN @Tipo = 'DEPOSITO' THEN @SaldoAnterior + @Monto
                 ELSE @SaldoAnterior - @Monto END;

        UPDATE CuentaAhorro SET Saldo = @SaldoNuevo WHERE CuentaId = @CuentaId;

        INSERT INTO MovimientoCuenta (CuentaId, Tipo, Monto, SaldoAnterior, SaldoNuevo, UsuarioId, Descripcion)
        VALUES (@CuentaId, @Tipo, @Monto, @SaldoAnterior, @SaldoNuevo, @UsuarioId, @Descripcion);

        INSERT INTO Bitacora (UsuarioId, Accion, Detalle)
        VALUES (@UsuarioId, @Tipo, CONCAT('Cuenta ', @CuentaId, ' monto Q', @Monto));

    COMMIT TRANSACTION;

    SELECT @SaldoNuevo AS SaldoNuevo;
END
GO

/* =====================================================================
   Datos de prueba
   ===================================================================== */
INSERT INTO Agencia (Nombre, Municipio, Departamento) VALUES
 (N'Agencia Central', N'Tactic', N'Alta Verapaz'),
 (N'Agencia Cobán',   N'Cobán',  N'Alta Verapaz');

INSERT INTO Rol (Nombre) VALUES ('Administrador'), ('Cajero'), ('AsesorCreditos');

-- Contraseña temporal; en el Paso 2 la app generará hashes reales con BCrypt
INSERT INTO Usuario (NombreUsuario, NombreCompleto, PasswordHash, RolId, AgenciaId) VALUES
 ('admin',  N'Administrador del sistema', 'PENDIENTE_HASH', 1, 1),
 ('cajero1', N'Ana López',                'PENDIENTE_HASH', 2, 1),
 ('asesor1', N'Carlos Pop',               'PENDIENTE_HASH', 3, 1);

INSERT INTO TipoCuenta (Nombre, TasaInteres, MontoMinimo) VALUES
 (N'Ahorro corriente',  3.50, 50),
 (N'Ahorro programado', 5.00, 100),
 (N'Plazo fijo',        7.25, 1000);

INSERT INTO TipoCredito (Nombre, TasaInteres, PlazoMaxMeses, MontoMaximo) VALUES
 (N'Consumo',      18.00, 60,  75000),
 (N'Agrícola',     14.00, 36, 100000),
 (N'Microempresa', 16.00, 48, 150000),
 (N'Vivienda',     11.50, 240, 500000);

INSERT INTO Asociado (DPI, Nombres, Apellidos, FechaNacimiento, Telefono, IngresoMensual, AgenciaId) VALUES
 ('1234567890101', N'María José', N'Caal Tiul',  '1992-04-15', '55551234', 4500, 1),
 ('2345678901201', N'Juan Pablo', N'Xol Choc',   '1985-09-02', '44445678', 6200, 1);

INSERT INTO CuentaAhorro (AsociadoId, TipoCuentaId) VALUES (1, 1), (2, 2);

-- Probar el procedimiento
EXEC sp_RegistrarMovimiento @CuentaId = 1, @Tipo = 'DEPOSITO', @Monto = 1500, @UsuarioId = 2, @Descripcion = N'Depósito inicial';
EXEC sp_RegistrarMovimiento @CuentaId = 1, @Tipo = 'RETIRO',   @Monto = 300,  @UsuarioId = 2;

-- Verificar
SELECT c.NumeroCuenta, a.Nombres + ' ' + a.Apellidos AS Asociado, c.Saldo
FROM CuentaAhorro c JOIN Asociado a ON a.AsociadoId = c.AsociadoId;

SELECT * FROM MovimientoCuenta ORDER BY Fecha;
GO
