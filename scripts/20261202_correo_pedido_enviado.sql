-- Idempotencia de correos de seguimiento al cliente (una fila por pedido + plantilla).

CREATE TABLE IF NOT EXISTS xqm_venta.correo_pedido_enviado (
    orden_id uuid NOT NULL,
    plantilla integer NOT NULL,
    enviado_en timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT pk_correo_pedido_enviado PRIMARY KEY (orden_id, plantilla),
    CONSTRAINT fk_correo_pedido_enviado_orden
        FOREIGN KEY (orden_id) REFERENCES xqm_venta.orden (orden_id) ON DELETE CASCADE
);
