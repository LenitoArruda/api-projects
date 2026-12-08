# Negócio

## O que é

Backend do site de portfólio profissional de **Lenito Arruda**, desenvolvedor web full-stack. O site reúne trajetória, habilidades, projetos e contato; esta API é a fonte dos dados dinâmicos: **habilidades** e **projetos**.

## Quem consome

A SPA `my-website`, que exibe os dados em inglês (padrão) ou português, conforme o idioma escolhido pelo visitante. O site só faz leituras (`GET`); criação, edição e exclusão são operações administrativas.

## Domínios

| Domínio | Rota base | Conteúdo |
|---|---|---|
| Skills (habilidades) | `/skills` | Nome, descrição bilíngue, nível em estrelas, anos de experiência, imagem |
| Projects (projetos) | `/projects` | Nome, descrições bilíngues (completa e curta), vídeo, site, GitHub e habilidades usadas |
| Experiences (experiência profissional) | `/experiences` | Empresa, cargo, local e período bilíngues, atividades ordenadas e habilidades usadas |

Contato e, em Sobre mim, a biografia, a formação, os certificados e os idiomas existem apenas no frontend (textos de tradução, conteúdo versionado e serviço de e-mail próprio); não fazem parte desta API. Da página Sobre mim, somente a **experiência profissional** vem daqui.

## Regras de negócio

1. **Conteúdo bilíngue**: campos sem sufixo (`Description`, `ShortDescription`) estão em inglês; campos com sufixo `Br` (`DescriptionBr`, `ShortDescriptionBr`) estão em português. Todo conteúdo textual novo deve ter as duas versões.
2. **Projeto ↔ habilidade**: relação muitos-para-muitos. Um projeto informa suas habilidades por `skillIds` na escrita e retorna `skills` completas na leitura.
3. **Habilidade "General"**: registro especial em `Skills` que representa a visão agregada de todas as habilidades. O frontend a identifica pelo `name` igual a `general` (sem diferenciar maiúsculas) e a usa como seleção padrão. Não a remova nem a renomeie.
4. **Seleção por id**: o frontend abre itens por `?skillId=` e `?projectId=`, portanto ids são estáveis e não devem ser reaproveitados.
5. **Sem invenção**: a API não gera nem completa dados; retorna apenas o que está no banco.
6. **Experiência ↔ habilidade**: relação muitos-para-muitos com ordem de exibição. Uma tecnologia só aparece numa experiência se já existir como habilidade; a API não cria habilidades a partir da experiência. Cargo e atividades têm sempre as duas versões de idioma; a empresa pode ter só o nome em inglês quando é igual nos dois idiomas (`companyBr` nulo).
