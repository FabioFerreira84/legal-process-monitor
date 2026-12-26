import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../tokens/api-base-url.token';
import {
  ContatoComercial,
  LancamentoFinanceiro,
  RentabilidadeProcesso,
  ResumoFinanceiroEscritorio,
  StatusLancamentoFinanceiro,
  TipoContatoComercial,
  TipoLancamentoFinanceiro
} from '../models/gestao.model';

@Injectable({ providedIn: 'root' })
export class GestaoApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = inject(API_BASE_URL);

  private headersTenant(tenantId: string): { headers: HttpHeaders } {
    return {
      headers: new HttpHeaders({
        'X-Tenant-Id': (tenantId || 'escritorio-ferreira').trim().toLowerCase()
      })
    };
  }

  consultarCnpjOficial(cnpj: string): Observable<{
    cnpj: string;
    razaoSocial: string;
    nomeFantasia?: string | null;
    situacaoCadastral?: string | null;
    municipio?: string | null;
    uf?: string | null;
    logradouro?: string | null;
    email?: string | null;
    telefone?: string | null;
  }> {
    const digitos = (cnpj || '').replace(/\D/g, '');
    return this.http.get<any>(`${this.baseUrl}/cadastros/cnpj/${encodeURIComponent(digitos)}`);
  }

  consultarCepOficial(cep: string): Observable<{
    cep: string;
    estado: string;
    cidade: string;
    bairro?: string | null;
    rua?: string | null;
  }> {
    const digitos = (cep || '').replace(/\D/g, '');
    return this.http.get<any>(`${this.baseUrl}/cadastros/cep/${encodeURIComponent(digitos)}`);
  }

  listarTagsProcesso(tenantId: string, cnj: string): Observable<Array<{ id: string; nome: string; corHex: string }>> {
    return this.http.get<Array<{ id: string; nome: string; corHex: string }>>(
      `${this.baseUrl}/processos/${encodeURIComponent(cnj)}/tags`,
      this.headersTenant(tenantId)
    );
  }

  adicionarTagProcesso(tenantId: string, cnj: string, nome: string, corHex = '#c9a24b'): Observable<{ id: string; nome: string; corHex: string }> {
    return this.http.post<{ id: string; nome: string; corHex: string }>(
      `${this.baseUrl}/processos/${encodeURIComponent(cnj)}/tags`,
      { nome, corHex },
      this.headersTenant(tenantId)
    );
  }

  removerTagProcesso(tenantId: string, cnj: string, tagId: string): Observable<void> {
    return this.http.delete<void>(
      `${this.baseUrl}/processos/${encodeURIComponent(cnj)}/tags/${encodeURIComponent(tagId)}`,
      this.headersTenant(tenantId)
    );
  }

  exportarLgpdContato(tenantId: string, contatoId: string): Observable<unknown> {
    return this.http.get(
      `${this.baseUrl}/governanca/lgpd/exportar-contato/${encodeURIComponent(contatoId)}`,
      this.headersTenant(tenantId)
    );
  }

  listarContatos(tenantId: string, tipo?: TipoContatoComercial): Observable<ContatoComercial[]> {
    const q = tipo !== undefined ? `?tipo=${tipo}` : '';
    return this.http.get<ContatoComercial[]>(`${this.baseUrl}/gestao/contatos${q}`, this.headersTenant(tenantId));
  }

  salvarContato(
    tenantId: string,
    payload: {
      id?: string;
      tipo: TipoContatoComercial;
      nome: string;
      documento?: string | null;
      email?: string | null;
      telefone?: string | null;
      categoria?: string | null;
      numeroProcessoPrincipal?: string | null;
      observacoes?: string | null;
    }
  ): Observable<ContatoComercial> {
    return this.http.post<ContatoComercial>(`${this.baseUrl}/gestao/contatos`, payload, this.headersTenant(tenantId));
  }

  removerContato(tenantId: string, id: string): Observable<{ removido: boolean }> {
    return this.http.delete<{ removido: boolean }>(`${this.baseUrl}/gestao/contatos/${encodeURIComponent(id)}`, this.headersTenant(tenantId));
  }

  listarLancamentos(tenantId: string, tipo?: TipoLancamentoFinanceiro): Observable<LancamentoFinanceiro[]> {
    const q = tipo !== undefined ? `?tipo=${tipo}` : '';
    return this.http.get<LancamentoFinanceiro[]>(`${this.baseUrl}/gestao/lancamentos${q}`, this.headersTenant(tenantId));
  }

  salvarLancamento(
    tenantId: string,
    payload: {
      id?: string;
      tipo: TipoLancamentoFinanceiro;
      status: StatusLancamentoFinanceiro;
      descricao: string;
      valor: number;
      dataVencimentoIso: string;
      categoria?: string | null;
      contatoId?: string | null;
      numeroProcesso?: string | null;
    }
  ): Observable<LancamentoFinanceiro> {
    return this.http.post<LancamentoFinanceiro>(`${this.baseUrl}/gestao/lancamentos`, payload, this.headersTenant(tenantId));
  }

  removerLancamento(tenantId: string, id: string): Observable<{ removido: boolean }> {
    return this.http.delete<{ removido: boolean }>(`${this.baseUrl}/gestao/lancamentos/${encodeURIComponent(id)}`, this.headersTenant(tenantId));
  }

  obterResumoFinanceiro(tenantId: string): Observable<ResumoFinanceiroEscritorio> {
    return this.http.get<ResumoFinanceiroEscritorio>(`${this.baseUrl}/gestao/resumo-financeiro`, this.headersTenant(tenantId));
  }

  obterRentabilidadePorProcesso(tenantId: string): Observable<RentabilidadeProcesso[]> {
    return this.http.get<RentabilidadeProcesso[]>(`${this.baseUrl}/gestao/rentabilidade`, this.headersTenant(tenantId));
  }
}
