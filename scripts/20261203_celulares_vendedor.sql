-- Yape y WhatsApp de la tienda: exactamente 9 dígitos que empiezan con 9 (celular Perú).
-- Se mantienen como texto (no numérico): son identificadores, no cantidades. El CHECK
-- garantiza en la base de datos lo mismo que valida el API (CelularPeru).
-- Antes de cambiar nada, normaliza lo existente; si queda algo inválido, el script falla
-- y no aplica ningún cambio (transacción).

BEGIN;

-- Vacíos -> NULL; quitar espacios, guiones y el prefijo +51.
UPDATE xqm_vendedor.vendedor
SET numero_yape = NULLIF(regexp_replace(regexp_replace(coalesce(numero_yape, ''), '\D', '', 'g'), '^51(9\d{8})$', '\1'), '')
WHERE numero_yape IS NOT NULL AND numero_yape !~ '^9[0-9]{8}$';

UPDATE xqm_vendedor.vendedor
SET numero_whatsapp = NULLIF(regexp_replace(regexp_replace(coalesce(numero_whatsapp, ''), '\D', '', 'g'), '^51(9\d{8})$', '\1'), '')
WHERE numero_whatsapp IS NOT NULL AND numero_whatsapp !~ '^9[0-9]{8}$';

ALTER TABLE xqm_vendedor.vendedor
    ALTER COLUMN numero_yape TYPE varchar(9),
    ALTER COLUMN numero_whatsapp TYPE varchar(9);

ALTER TABLE xqm_vendedor.vendedor DROP CONSTRAINT IF EXISTS ck_vendedor_numero_yape;
ALTER TABLE xqm_vendedor.vendedor DROP CONSTRAINT IF EXISTS ck_vendedor_numero_whatsapp;

ALTER TABLE xqm_vendedor.vendedor
    ADD CONSTRAINT ck_vendedor_numero_yape CHECK (numero_yape IS NULL OR numero_yape ~ '^9[0-9]{8}$'),
    ADD CONSTRAINT ck_vendedor_numero_whatsapp CHECK (numero_whatsapp IS NULL OR numero_whatsapp ~ '^9[0-9]{8}$');

COMMIT;
