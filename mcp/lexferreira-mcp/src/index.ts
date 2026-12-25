import { McpServer } from '@modelcontextprotocol/sdk/server/mcp.js';
import { StdioServerTransport } from '@modelcontextprotocol/sdk/server/stdio.js';
import { z } from 'zod';

const BASE_URL = (process.env.LEXFERREIRA_API_URL || 'http://localhost:5000').replace(/\/+$/, '');
const API_KEY = process.env.LEXFERREIRA_API_KEY?.trim() || '';
const TENANT_ID = process.env.LEXFERREIRA_TENANT_ID?.trim() || '';

function buildHeaders(extra?: Record<string, string>): Record<string, string> {
  const headers: Record<string, string> = {
    Accept: 'application/json',
    ...extra
  };
  if (API_KEY) headers['X-Api-Key'] = API_KEY;
  if (TENANT_ID) headers['X-Tenant-Id'] = TENANT_ID;
  return headers;
}

async function callApi(path: string, init?: RequestInit): Promise<string> {
  const res = await fetch(`${BASE_URL}${path}`, {
    ...init,
    headers: buildHeaders(init?.headers as Record<string, string> | undefined)
  });

  const text = await res.text();
  if (!res.ok) {
    throw new Error(`HTTP ${res.status}: ${text.slice(0, 400)}`);
  }
  return text;
}

function asTextResult(payload: string) {
  return { content: [{ type: 'text' as const, text: payload }] };
}

const server = new McpServer({
  name: 'lexferreira-mcp',
  version: '1.0.0'
});

server.tool(
  'buscar_jurisprudencia',
  'Pesquisa publicações e jurisprudência oficial em tempo real no DJEN / CNJ sem inventar dados.',
  {
    termo: z.string().min(3).describe('Termo de busca (ex.: prescrição intercorrente, dano moral)'),
    tribunal: z.string().optional().describe('Sigla opcional do tribunal (STJ, TJSP, TJRJ, TRF2, TRF3, TRT1)'),
    limite: z.number().int().min(1).max(30).default(10).describe('Quantidade máxima de resultados (1–30)')
  },
  async ({ termo, tribunal, limite }) => {
    const params = new URLSearchParams({ termo, limite: String(limite) });
    if (tribunal) params.set('tribunal', tribunal);
    return asTextResult(await callApi(`/api/jurisprudencia/buscar?${params.toString()}`));
  }
);

server.tool(
  'consultar_processo',
  'Consulta um processo judicial pelo número CNJ (com ou sem máscara).',
  {
    numeroCnj: z.string().min(10).describe('Número CNJ do processo')
  },
  async ({ numeroCnj }) => {
    return asTextResult(await callApi(`/api/processos/${encodeURIComponent(numeroCnj)}`));
  }
);

server.tool(
  'calcular_prazo_forense',
  'Calcula termo fatal de prazo em dias úteis segundo o CPC/2015, Lei 14.759/2023 e Res. CNJ 455/2022.',
  {
    dataMarco: z.string().describe('Data marco no formato YYYY-MM-DD ou DD/MM/YYYY'),
    diasUteis: z.number().int().min(1).max(180).default(15),
    tribunal: z.string().default('TJSP'),
    prazoEmDobro: z.boolean().default(false),
    ehDisponibilizacaoDjen: z.boolean().default(true)
  },
  async ({ dataMarco, diasUteis, tribunal, prazoEmDobro, ehDisponibilizacaoDjen }) => {
    const params = new URLSearchParams({
      dataMarco,
      diasUteis: String(diasUteis),
      tribunal,
      prazoEmDobro: String(prazoEmDobro),
      ehDisponibilizacaoDjen: String(ehDisponibilizacaoDjen)
    });
    return asTextResult(await callApi(`/api/processos/calcular-prazo?${params.toString()}`));
  }
);

server.tool(
  'consultar_base_com_fonte',
  'Consulta a base do próprio workspace retornando exclusivamente citações reais (zero alucinação / LGPD).',
  {
    pergunta: z.string().min(3).describe('Pergunta ou termos para buscar nas teses e contatos do workspace')
  },
  async ({ pergunta }) => {
    return asTextResult(
      await callApi('/api/assistente/consultar', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ pergunta })
      })
    );
  }
);

server.tool(
  'obter_rentabilidade_processos',
  'Retorna margem realizada, projetada e percentual por processo CNJ no workspace.',
  {},
  async () => {
    return asTextResult(await callApi('/api/gestao/rentabilidade'));
  }
);

server.tool(
  'criar_status_link',
  'Gera um Status Link revogável sem senha com resumo em linguagem simples pronto para WhatsApp.',
  {
    numeroProcesso: z.string().min(5),
    statusAtual: z.string().min(2),
    resumoSimples: z.string().min(5),
    tribunal: z.string().default('TJSP'),
    classe: z.string().default('Processo Judicial'),
    validadeDias: z.number().int().min(1).max(365).default(30)
  },
  async (body) => {
    return asTextResult(
      await callApi('/api/status-links', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(body)
      })
    );
  }
);

async function main() {
  const transport = new StdioServerTransport();
  await server.connect(transport);
}

main().catch((err) => {
  console.error('Erro ao iniciar lexferreira-mcp:', err);
  process.exit(1);
});
