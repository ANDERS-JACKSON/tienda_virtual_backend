-- Libro de Reclamaciones público (Ley 29571). No reemplaza xqm_soporte.reclamo,
-- que sigue siendo el reclamo de una compra ya hecha y con sesión.

CREATE TABLE IF NOT EXISTS xqm_soporte.libro_reclamacion (
    libro_reclamacion_id uuid PRIMARY KEY,
    numero varchar(20) NOT NULL,
    tipo varchar(10) NOT NULL,
    nombre_consumidor varchar(200) NOT NULL,
    tipo_documento varchar(10) NOT NULL,
    numero_documento varchar(20) NOT NULL,
    domicilio varchar(300) NOT NULL,
    correo varchar(255) NOT NULL,
    telefono varchar(20) NULL,
    es_menor_de_edad boolean NOT NULL DEFAULT false,
    nombre_apoderado varchar(200) NULL,
    bien_contratado varchar(10) NOT NULL,
    descripcion_bien varchar(500) NOT NULL,
    monto_reclamado numeric(10,2) NULL,
    numero_orden varchar(20) NULL,
    detalle text NOT NULL,
    pedido_consumidor text NOT NULL,
    estado varchar(12) NOT NULL DEFAULT 'pendiente',
    fecha timestamptz NOT NULL DEFAULT now(),
    fecha_limite_respuesta timestamptz NOT NULL,
    constancia_enviada_en timestamptz NULL,
    CONSTRAINT uq_libro_reclamacion_numero UNIQUE (numero),
    CONSTRAINT chk_libro_tipo CHECK (tipo IN ('reclamo', 'queja')),
    CONSTRAINT chk_libro_bien CHECK (bien_contratado IN ('producto', 'servicio')),
    CONSTRAINT chk_libro_estado CHECK (estado IN ('pendiente', 'respondido')),
    CONSTRAINT chk_libro_documento CHECK (tipo_documento IN ('DNI', 'CE', 'PASAPORTE', 'RUC')),
    CONSTRAINT chk_libro_apoderado CHECK (es_menor_de_edad = false OR nombre_apoderado IS NOT NULL)
);

CREATE INDEX IF NOT EXISTS idx_libro_reclamacion_estado
    ON xqm_soporte.libro_reclamacion (estado, fecha_limite_respuesta);

SELECT 'libro_reclamacion listo.' AS resultado;
