import { Component, EventEmitter, Input, Output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MinutaProcessualGerada } from '../models/processo.model';

@Component({
  selector: 'app-minuta-modal',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="modal-backdrop animate-fade-in" (click)="fechar.emit()">
      <div class="magistrado-modal-card animate-slide-up mn-modal" (click)="$event.stopPropagation()">
        <div class="modal-close-header">
          <span class="modal-badge-court">MINUTA PROCESSUAL CONTEXTUALIZADA (.DOC WORD ABNT/FORENSE)</span>
          <button class="close-btn" (click)="fechar.emit()" type="button" aria-label="Fechar">×</button>
        </div>

        <div class="mn-head">
          <h4 class="mn-title">{{ minuta.tituloPeca }}</h4>
          <span class="mn-sub">
            Processo: <strong>{{ minuta.numeroProcesso }}</strong> • Tempestividade calculada automaticamente pelo CPC/2015 + Res. CNJ 455/2022
          </span>
        </div>

        <div class="mn-body">
          <label class="mn-label">Revise ou complemente o texto antes de exportar para Microsoft Word:</label>
          <textarea
            class="mn-textarea"
            [ngModel]="textoEditavel"
            (ngModelChange)="textoEditavelChange.emit($event)"
            rows="16"
          ></textarea>
        </div>

        <div class="modal-footer-actions mn-footer">
          <div class="mn-actions">
            <button type="button" class="mn-btn-word" (click)="baixarWord.emit()">Baixar Peça (.DOC ABNT)</button>
            <button type="button" class="mn-btn-copy" (click)="copiar.emit()">
              {{ copiada ? 'Peça Copiada' : 'Copiar Peça Inteira' }}
            </button>
          </div>
          <button class="btn-close-modal" (click)="fechar.emit()" type="button">Fechar</button>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .mn-modal { max-width: 860px; }
    .mn-head { margin-bottom: 10px; }
    .mn-title { color: #f8fafc; margin: 0 0 4px; }
    .mn-sub { font-size: 0.78rem; color: #93c5fd; }
    .mn-body { margin-bottom: 12px; }
    .mn-label { display: block; font-size: 0.76rem; color: #94a3b8; margin-bottom: 6px; }
    .mn-textarea { width: 100%; box-sizing: border-box; padding: 14px; border-radius: 10px; background: #0f172a; border: 1px solid rgba(139,92,246,0.45); color: #f8fafc; font-family: Georgia, 'Times New Roman', serif; font-size: 0.86rem; line-height: 1.55; }
    .mn-footer { display: flex; justify-content: space-between; flex-wrap: wrap; gap: 10px; }
    .mn-actions { display: flex; flex-wrap: wrap; gap: 8px; }
    .mn-btn-word { padding: 9px 18px; border-radius: 8px; background: #2563eb; border: none; color: #fff; font-weight: 700; font-size: 0.84rem; cursor: pointer; }
    .mn-btn-copy { padding: 9px 16px; border-radius: 8px; background: rgba(16,185,129,0.22); border: 1px solid rgba(16,185,129,0.5); color: #6ee7b7; font-weight: 700; font-size: 0.84rem; cursor: pointer; }
  `]
})
export class MinutaModalComponent {
  @Input({ required: true }) minuta!: MinutaProcessualGerada;
  @Input() textoEditavel = '';
  @Input() copiada = false;

  @Output() fechar = new EventEmitter<void>();
  @Output() textoEditavelChange = new EventEmitter<string>();
  @Output() baixarWord = new EventEmitter<void>();
  @Output() copiar = new EventEmitter<void>();
}
