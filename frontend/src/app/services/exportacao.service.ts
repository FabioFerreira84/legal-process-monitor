import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../tokens/api-base-url.token';

@Injectable({ providedIn: 'root' })
export class ExportacaoService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = inject(API_BASE_URL);

  private headersTenant(tenantId: string): { headers: HttpHeaders } {
    return {
      headers: new HttpHeaders({
        'X-Tenant-Id': (tenantId || 'escritorio-ferreira').trim().toLowerCase()
      })
    };
  }

  obterUrlExportarPdf(
    numeroProcesso: string,
    params?: {
      dataMarco?: string;
      diasUteis?: number;
      tribunal?: string;
      classe?: string;
      orgaoJulgador?: string;
      ultimoAndamento?: string;
    }
  ): string {
    const q = new URLSearchParams();
    if (params?.dataMarco) q.set('dataMarco', params.dataMarco);
    if (params?.diasUteis) q.set('diasUteis', String(params.diasUteis));
    if (params?.tribunal) q.set('tribunal', params.tribunal);
    if (params?.classe) q.set('classe', params.classe);
    if (params?.orgaoJulgador) q.set('orgaoJulgador', params.orgaoJulgador);
    if (params?.ultimoAndamento) q.set('ultimoAndamento', params.ultimoAndamento.slice(0, 600));
    const qs = q.toString();
    return `${this.baseUrl}/processos/${encodeURIComponent(numeroProcesso)}/exportar-pdf${qs ? '?' + qs : ''}`;
  }

  baixarDossiePdfBlob(
    numeroProcesso: string,
    params?: {
      dataMarco?: string;
      diasUteis?: number;
      tribunal?: string;
      classe?: string;
      orgaoJulgador?: string;
      ultimoAndamento?: string;
    }
  ): Observable<Blob> {
    return this.http.get(this.obterUrlExportarPdf(numeroProcesso, params), { responseType: 'blob' });
  }

  baixarDossieWordBlob(
    numeroProcesso: string,
    params?: {
      tribunal?: string;
      classe?: string;
      orgaoJulgador?: string;
      ultimoAndamento?: string;
    }
  ): Observable<Blob> {
    const q = new URLSearchParams();
    if (params?.tribunal) q.set('tribunal', params.tribunal);
    if (params?.classe) q.set('classe', params.classe);
    if (params?.orgaoJulgador) q.set('orgaoJulgador', params.orgaoJulgador);
    if (params?.ultimoAndamento) q.set('ultimoAndamento', params.ultimoAndamento);
    const qs = q.toString();
    const url = `${this.baseUrl}/exportacoes/processos/${encodeURIComponent(numeroProcesso)}/dossie.docx${qs ? `?${qs}` : ''}`;
    return this.http.get(url, { responseType: 'blob' });
  }

  baixarContatosExcelBlob(tenantId: string): Observable<Blob> {
    return this.http.get(`${this.baseUrl}/exportacoes/contatos.xlsx`, {
      ...this.headersTenant(tenantId),
      responseType: 'blob'
    });
  }

  baixarFinanceiroExcelBlob(tenantId: string): Observable<Blob> {
    return this.http.get(`${this.baseUrl}/exportacoes/financeiro.xlsx`, {
      ...this.headersTenant(tenantId),
      responseType: 'blob'
    });
  }

  baixarPrazoIcsBlob(
    numeroProcesso: string,
    params?: { dataMarco?: string; diasUteis?: number; tribunal?: string; classe?: string; orgaoJulgador?: string; prazoEmDobro?: boolean }
  ): Observable<Blob> {
    const q = new URLSearchParams();
    if (params?.dataMarco) q.set('dataMarco', params.dataMarco);
    if (params?.diasUteis) q.set('diasUteis', String(params.diasUteis));
    if (params?.tribunal) q.set('tribunal', params.tribunal);
    if (params?.classe) q.set('classe', params.classe);
    if (params?.orgaoJulgador) q.set('orgaoJulgador', params.orgaoJulgador);
    if (params?.prazoEmDobro) q.set('prazoEmDobro', 'true');
    const qs = q.toString();
    return this.http.get(
      `${this.baseUrl}/produtividade/processos/${encodeURIComponent(numeroProcesso)}/exportar-ics${qs ? `?${qs}` : ''}`,
      { responseType: 'blob' }
    );
  }
}
