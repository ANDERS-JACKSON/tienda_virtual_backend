BEGIN;

ALTER TABLE xqm_seguridad.persona
  ALTER COLUMN numero_documento DROP NOT NULL;

DROP INDEX IF EXISTS xqm_seguridad.uq_persona_tipo_numero;
CREATE UNIQUE INDEX IF NOT EXISTS uq_persona_tipo_numero
  ON xqm_seguridad.persona (tipo_documento, numero_documento)
  WHERE numero_documento IS NOT NULL;

ALTER TABLE xqm_seguridad.usuario
  ADD COLUMN IF NOT EXISTS token_activacion_hash varchar(64),
  ADD COLUMN IF NOT EXISTS token_activacion_expira timestamptz,
  ADD COLUMN IF NOT EXISTS activado_en timestamptz;

CREATE INDEX IF NOT EXISTS idx_usuario_token_activacion
  ON xqm_seguridad.usuario (token_activacion_hash)
  WHERE token_activacion_hash IS NOT NULL;

COMMIT;
