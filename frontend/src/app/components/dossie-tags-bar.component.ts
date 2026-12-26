import { Component, Input, OnChanges, SimpleChanges, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ProcessoService } from '../services/processo.service';
import { normalizarNomeTag } from './dossie-tags.utils';

@Component({
  selector: 'app-dossie-tags-bar',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="proc-tags-bar">
      @for (tag of tags(); track tag.id) {
        <span class="proc-tag-chip" [style.border-color]="tag.corHex">
          <span>{{ tag.nome }}</span>
          <button type="button" class="proc-tag-remove" (click)="remover(tag.id)" title="Remover tag">×</button>
        </span>
      }
      <form class="proc-tag-form" (ngSubmit)="adicionar()">
        <input
          type="text"
          class="proc-tag-input"
          [(ngModel)]="novaTag"
          name="novaTag"
          placeholder="+ tag do processo"
          maxlength="32"
        />
        <button type="submit" class="proc-tag-add">Adicionar</button>
      </form>
      @if (erro()) {
        <span class="proc-tag-err">{{ erro() }}</span>
      }
    </div>
  `,
  styles: [`
    .proc-tags-bar { display: flex; align-items: center; gap: 0.5rem; flex-wrap: wrap; margin: 0.8rem 0 0.9rem; padding: 0.65rem 0; border-top: 1px solid var(--border-subtle, rgba(255,255,255,0.06)); border-bottom: 1px solid var(--border-subtle, rgba(255,255,255,0.06)); }
    .proc-tag-chip { display: inline-flex; align-items: center; gap: 0.3rem; padding: 0.2rem 0.6rem; border-radius: 999px; border: 1px solid #c9a24b; background: rgba(201,162,75,0.1); color: var(--text-primary, #f1f5f9); font-size: 0.74rem; }
    .proc-tag-remove { background: none; border: none; color: #94a3b8; cursor: pointer; padding: 0; line-height: 1; font-size: 0.85rem; }
    .proc-tag-remove:hover { color: #f87171; }
    .proc-tag-form { display: inline-flex; align-items: center; gap: 0.35rem; }
    .proc-tag-input { padding: 0.24rem 0.6rem; border-radius: 999px; border: 1px solid var(--border-strong, rgba(255,255,255,0.14)); background: var(--bg-app, #090b10); color: var(--text-primary, #f1f5f9); font-size: 0.74rem; width: 145px; }
    .proc-tag-add { padding: 0.24rem 0.65rem; border-radius: 999px; border: 1px solid rgba(201,162,75,0.45); background: transparent; color: var(--accent-gold, #e5c982); font-size: 0.73rem; font-weight: 600; cursor: pointer; }
    .proc-tag-add:hover { background: rgba(201,162,75,0.14); }
    .proc-tag-err { font-size: 0.72rem; color: #fca5a5; }
  `]
})
export class DossieTagsBarComponent implements OnChanges {
  private readonly processoService = inject(ProcessoService);

  @Input({ required: true }) tenantId = 'escritorio-ferreira';
  @Input({ required: true }) cnj = '';

  readonly tags = signal<Array<{ id: string; nome: string; corHex: string }>>([]);
  readonly erro = signal<string | null>(null);
  novaTag = '';

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['cnj'] || changes['tenantId']) {
      this.carregar();
    }
  }

  carregar(): void {
    if (!this.cnj) {
      this.tags.set([]);
      return;
    }
    this.erro.set(null);
    this.processoService.listarTagsProcesso(this.tenantId, this.cnj).subscribe({
      next: list => this.tags.set(list),
      error: () => this.tags.set([])
    });
  }

  adicionar(): void {
    const valid = normalizarNomeTag(this.novaTag);
    if (!valid || !this.cnj) return;
    this.erro.set(null);
    this.processoService.adicionarTagProcesso(this.tenantId, this.cnj, valid).subscribe({
      next: () => {
        this.novaTag = '';
        this.carregar();
      },
      error: () => this.erro.set('Erro ao salvar tag.')
    });
  }

  remover(tagId: string): void {
    if (!this.cnj) return;
    this.processoService.removerTagProcesso(this.tenantId, this.cnj, tagId).subscribe({
      next: () => this.carregar(),
      error: () => this.erro.set('Erro ao remover tag.')
    });
  }
}
