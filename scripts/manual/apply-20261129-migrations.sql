-- Alternativa manual a `dotnet ef database update` para as migrations de 29/11/2026
-- (AddProjectDatesAndAiUsage e AddSkillCapabilitiesAndProjectSkillUsage).
-- Idempotente: pode rodar mais de uma vez. Use só se não puder rodar o dotnet ef.
BEGIN;

ALTER TABLE "Projects" ADD COLUMN IF NOT EXISTS "AiUsage" text NOT NULL DEFAULT 'none';
ALTER TABLE "Projects" ADD COLUMN IF NOT EXISTS "EndDate" date NULL;
ALTER TABLE "Projects" ADD COLUMN IF NOT EXISTS "StartDate" date NULL;

ALTER TABLE "Skills" ADD COLUMN IF NOT EXISTS "Capabilities" text[] NOT NULL DEFAULT ARRAY[]::text[];
ALTER TABLE "Skills" ADD COLUMN IF NOT EXISTS "CapabilitiesBr" text[] NOT NULL DEFAULT ARRAY[]::text[];
ALTER TABLE "ProjectSkill" ADD COLUMN IF NOT EXISTS "Usage" text NULL;
ALTER TABLE "ProjectSkill" ADD COLUMN IF NOT EXISTS "UsageBr" text NULL;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261129120000_AddProjectDatesAndAiUsage', '9.0.6'),
       ('20261129130000_AddSkillCapabilitiesAndProjectSkillUsage', '9.0.6')
ON CONFLICT ("MigrationId") DO NOTHING;

COMMIT;
