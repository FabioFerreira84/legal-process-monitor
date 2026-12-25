# LexFerreira MCP Server (`lexferreira-mcp`)

Servidor **MCP (`stdio`)** fino e seguro que conecta IAs (**Antigravity, Claude Desktop, Cursor**) à API **LexFerreira / LegalProcess Monitor** sem alterar uma linha da API `.NET 9`.

## Tools expostas (apenas operações seguras — sem `DELETE`)
- `buscar_jurisprudencia` — pesquisa oficial em tempo real no DJEN / CNJ
- `consultar_processo` — consulta processo pelo CNJ
- `calcular_prazo_forense` — cálculo CPC/2015 + Lei 14.759/2023 + Res. CNJ 455/2022
- `consultar_base_com_fonte` — consulta restrita ao workspace com citação literal
- `obter_rentabilidade_processos` — margem realizada e projetada por processo
- `criar_status_link` — link revogável sem senha + mensagem WhatsApp

## Build

```bash
cd mcp/lexferreira-mcp
npm install
npm run build
```

## Configuração no cliente MCP (Claude Desktop / Cursor / Antigravity)

```json
{
  "mcpServers": {
    "lexferreira": {
      "command": "node",
      "args": ["C:/CAMINHO/PARA/legal-process-monitor/mcp/lexferreira-mcp/dist/index.js"],
      "env": {
        "LEXFERREIRA_API_URL": "http://localhost:5000",
        "LEXFERREIRA_API_KEY": "COLE_SUA_CHAVE_lf_live_AQUI",
        "LEXFERREIRA_TENANT_ID": "escritorio-ferreira"
      }
    }
  }
}
```

> **Segurança / LGPD:** nunca faça commit da `LEXFERREIRA_API_KEY`. Lembre-se de que qualquer texto retornado por uma tool MCP é enviado ao provedor da IA conectada — utilize apenas em workspaces autorizados.
