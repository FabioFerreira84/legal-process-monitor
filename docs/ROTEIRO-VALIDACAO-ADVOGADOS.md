# Roteiro de Validação Real com Advogados (Piloto 7 Dias)

> Objetivo: validar na rotina real de **1–2 advogados** o que funciona e o que atrapalha antes de adicionar qualquer nova feature.

## Checklist de Setup (Dia 0)
- [ ] Subir API com `ASPNETCORE_ENVIRONMENT=Production` (`Auth:EnforceOnLegacyRoutes = true`).
- [ ] Criar 1 conta `Admin` (sócio) e 1 conta `Advogado` no tenant real do escritório.
- [ ] Configurar OAB(s) em **Workspace Multi-Tenant** e 1 webhook real (Slack/Teams/Discord).
- [ ] Cadastrar 3–5 clientes reais com CNPJ/CEP em **Contatos**.

## Fluxos para testar durante a semana (Dias 1–6)
1. **Inbox (`Triagem`):** Varrer DJEN, usar `POST /api/publicacoes/classificar` para conferir tipo de ato/prazo sugerido, converter publicações reais em prazo.
2. **Prazos (`Quadro` & `Agenda`):** Arrastar cards entre colunas, conferir feriados/recesso na Agenda, baixar `.ics` com data fatal real e importar no Google Calendar/Outlook.
3. **Dossiê:** Consultar autos reais, conferir Capa, fixar tags, exportar **PDF** (`QuestPDF`) e **Word (`.docx`)**.
4. **Gerador de Peças & Polo:** Definir **`Autor` / `Réu`** por processo, gerar `Procuração`, `Juntada` e `Contestação`/`Inicial` com dados reais do cliente e abrir o `.docx` no Microsoft Word.
5. **Jurisprudência → Banco de Teses:** Buscar julgados oficiais (DJEN/STJ) e clicar em **Salvar como Precedente**.
6. **Financeiro:** Lançar honorários e custas, dar baixa em 1 clique e baixar planilha **`.xlsx`**.
7. **Segurança & Governança:** Testar que usuário `Advogado` **não** consegue executar Backup (`Requer login Administrador`), gerar 1 `Link de Acompanhamento (Cliente)` e testar **Dados LGPD**.

## Métricas de Sucesso (Dia 7)
- Zero perda ou divergência de prazo em comparação ao PJe/e-SAJ oficial.
- Tempo médio para gerar uma Procuração/Juntada preenchida: **< 30 segundos**.
- Top 3 incômodos relatados pelo advogado viram prioridade do próximo ciclo.
