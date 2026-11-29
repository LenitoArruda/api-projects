-- Seed da spec 002-skill-capabilities-project-usage: capacidades das skills (PT/EN).
--
-- Origem: capacidades derivadas do currículo do dono.
-- Pré-requisito: migration 20261129130000_AddSkillCapabilitiesAndProjectSkillUsage aplicada.
--
-- Comportamento:
--   * Atualiza "Capabilities" e "CapabilitiesBr" das skills existentes, comparando o nome
--     sem diferenciar maiúsculas e ignorando espaços nas pontas: lower(btrim("Skills"."Name")).
--   * Cada skill do conteúdo aceita aliases óbvios de nome (lista "aliases" abaixo), por exemplo
--     "Postgre"/"Postgres" -> PostgreSQL, "NodeJS"/"Node" -> Node.js, "dotnet"/"ASP.NET" -> .NET.
--   * Skills que não existirem no banco são ignoradas (nenhuma é criada).
--   * Idempotente: reexecutar grava os mesmos valores (as listas são substituídas, não somadas).
--   * Não grava "Usage"/"UsageBr" do vínculo projeto-skill (não há texto de uso por projeto).
--
-- Uso (conexão direta, porta 5432):
--   psql "$DATABASE_URL" -v ON_ERROR_STOP=1 -f scripts/seed/002-skill-capabilities.sql
--
-- Ao final, a consulta de conferência lista as skills atualizadas e a quantidade de itens.

BEGIN;

WITH content (skill, aliases, capabilities, capabilities_br) AS (
    VALUES
    -- React
    ('React', ARRAY['react', 'reactjs', 'react.js']::text[],
        ARRAY[
            'Build new frontends for legacy system modernization',
            'Build real-time interfaces with SignalR',
            'Develop features in collaboration with Product Designers',
            'Build TypeScript web platforms (projects, events, donations)'
        ]::text[],
        ARRAY[
            'Construir novos frontends na modernização de sistemas legados',
            'Construir interfaces em tempo real com SignalR',
            'Desenvolver funcionalidades em colaboração com Product Designers',
            'Construir plataformas web em TypeScript (projetos, eventos, doações)'
        ]::text[]),
    -- TypeScript
    ('TypeScript', ARRAY['typescript', 'ts']::text[],
        ARRAY[
            'Type React and Node.js applications',
            'Build maintainable frontend architecture'
        ]::text[],
        ARRAY[
            'Tipar aplicações React e Node.js',
            'Construir arquitetura de frontend sustentável'
        ]::text[]),
    -- JavaScript
    ('JavaScript', ARRAY['javascript', 'js']::text[],
        ARRAY[
            'Automate lead and client data (Excel processing and deduplication)',
            'Build sales pages and tracking integrations',
            'Maintain websites with HTML, CSS and JavaScript'
        ]::text[],
        ARRAY[
            'Automatizar dados de leads e clientes (processamento e deduplicação de Excel)',
            'Criar páginas de vendas e integrações de rastreamento',
            'Manter sites com HTML, CSS e JavaScript'
        ]::text[]),
    -- MUI
    ('MUI', ARRAY['mui', 'material ui', 'material-ui', 'materialui']::text[],
        ARRAY[
            'Build interfaces with Material UI components'
        ]::text[],
        ARRAY[
            'Construir interfaces com componentes Material UI'
        ]::text[]),
    -- Node.js
    ('Node.js', ARRAY['node.js', 'nodejs', 'node', 'node js']::text[],
        ARRAY[
            'Build GraphQL aggregators integrating .NET APIs',
            'Build back ends for web platforms',
            'Automate data processing with custom scripts'
        ]::text[],
        ARRAY[
            'Construir agregadores GraphQL integrando APIs .NET',
            'Construir back ends de plataformas web',
            'Automatizar processamento de dados com scripts personalizados'
        ]::text[]),
    -- C#
    ('C#', ARRAY['c#', 'csharp', 'c sharp']::text[],
        ARRAY[
            'Build .NET APIs with business rules',
            'Implement real-time workflows with SignalR'
        ]::text[],
        ARRAY[
            'Construir APIs .NET com regras de negócio',
            'Implementar fluxos em tempo real com SignalR'
        ]::text[]),
    -- .NET
    ('.NET', ARRAY['.net', 'dotnet', 'asp.net', 'asp.net core', '.net core']::text[],
        ARRAY[
            'Build APIs integrated through a GraphQL aggregator',
            'Implement automatic lead distribution workflows',
            'Integrate WhatsApp and Outlook in omnichannel communication'
        ]::text[],
        ARRAY[
            'Construir APIs integradas por um agregador GraphQL',
            'Implementar fluxos de distribuição automática de leads',
            'Integrar WhatsApp e Outlook em comunicação omnichannel'
        ]::text[]),
    -- GraphQL
    ('GraphQL', ARRAY['graphql']::text[],
        ARRAY[
            'Aggregate backend services through a Node.js GraphQL layer'
        ]::text[],
        ARRAY[
            'Agregar serviços de backend por uma camada GraphQL em Node.js'
        ]::text[]),
    -- PostgreSQL
    ('PostgreSQL', ARRAY['postgresql', 'postgres', 'postgre']::text[],
        ARRAY[
            'Model and query relational data for web applications'
        ]::text[],
        ARRAY[
            'Modelar e consultar dados relacionais para aplicações web'
        ]::text[]),
    -- MySQL
    ('MySQL', ARRAY['mysql']::text[],
        ARRAY[
            'Build inventory systems with Java and MySQL'
        ]::text[],
        ARRAY[
            'Construir sistemas de inventário com Java e MySQL'
        ]::text[]),
    -- MongoDB
    ('MongoDB', ARRAY['mongodb', 'mongo']::text[],
        ARRAY[
            'Store data for web applications in document databases'
        ]::text[],
        ARRAY[
            'Armazenar dados de aplicações web em bancos de documentos'
        ]::text[]),
    -- Git
    ('Git', ARRAY['git']::text[],
        ARRAY[
            'Collaborate with Git in Agile/SCRUM teams'
        ]::text[],
        ARRAY[
            'Colaborar com Git em times Ágeis/SCRUM'
        ]::text[]),
    -- GitHub
    ('GitHub', ARRAY['github']::text[],
        ARRAY[
            'Host and collaborate on code repositories'
        ]::text[],
        ARRAY[
            'Hospedar e colaborar em repositórios de código'
        ]::text[]),
    -- HTML
    ('HTML', ARRAY['html', 'html5']::text[],
        ARRAY[
            'Maintain and update institutional websites'
        ]::text[],
        ARRAY[
            'Manter e atualizar sites institucionais'
        ]::text[]),
    -- CSS
    ('CSS', ARRAY['css', 'css3']::text[],
        ARRAY[
            'Style and update institutional websites'
        ]::text[],
        ARRAY[
            'Estilizar e atualizar sites institucionais'
        ]::text[])
)
UPDATE "Skills" AS s
SET "Capabilities" = c.capabilities,
    "CapabilitiesBr" = c.capabilities_br
FROM content AS c
WHERE lower(btrim(s."Name")) = ANY (c.aliases);

COMMIT;

-- Conferência: skills com capacidades cadastradas.
SELECT "Id", "Name",
       cardinality("Capabilities") AS capabilities,
       cardinality("CapabilitiesBr") AS capabilities_br
FROM "Skills"
ORDER BY "Name";
