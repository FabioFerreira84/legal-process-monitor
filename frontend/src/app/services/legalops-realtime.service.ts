import { Injectable, signal } from '@angular/core';
import * as signalR from '@microsoft/signalr';
import { LegalOpsEvento } from '../models/gestao.model';

@Injectable({ providedIn: 'root' })
export class LegalOpsRealtimeService {
  private connection: signalR.HubConnection | null = null;
  private tenantAtual: string | null = null;

  readonly conectado = signal(false);
  readonly ultimoEvento = signal<LegalOpsEvento | null>(null);
  readonly totalEventos = signal(0);

  private readonly hubUrl =
    typeof window !== 'undefined' && window.location.hostname === 'localhost'
      ? 'http://localhost:5000/hubs/legalops'
      : 'https://legal-process-monitor-api.onrender.com/hubs/legalops';

  async conectar(tenantId: string): Promise<void> {
    const normalizado = (tenantId || 'escritorio-ferreira').trim().toLowerCase();

    if (this.connection && this.connection.state === signalR.HubConnectionState.Connected) {
      if (this.tenantAtual !== normalizado) {
        if (this.tenantAtual) {
          await this.connection.invoke('SairDoWorkspace', this.tenantAtual).catch(() => undefined);
        }
        await this.connection.invoke('EntrarNoWorkspace', normalizado).catch(() => undefined);
        this.tenantAtual = normalizado;
      }
      return;
    }

    if (!this.connection) {
      this.connection = new signalR.HubConnectionBuilder()
        .withUrl(this.hubUrl, { withCredentials: true })
        .withAutomaticReconnect([0, 2000, 5000, 15000])
        .configureLogging(signalR.LogLevel.Warning)
        .build();

      this.connection.on('legalopsEvento', (evento: LegalOpsEvento) => {
        this.ultimoEvento.set(evento);
        this.totalEventos.update(n => n + 1);
      });

      this.connection.onreconnected(async () => {
        this.conectado.set(true);
        if (this.tenantAtual) {
          await this.connection?.invoke('EntrarNoWorkspace', this.tenantAtual).catch(() => undefined);
        }
      });

      this.connection.onreconnecting(() => this.conectado.set(false));
      this.connection.onclose(() => this.conectado.set(false));
    }

    try {
      await this.connection.start();
      this.conectado.set(true);
      await this.connection.invoke('EntrarNoWorkspace', normalizado);
      this.tenantAtual = normalizado;
    } catch {
      this.conectado.set(false);
    }
  }
}
