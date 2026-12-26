import { Component, Input } from '@angular/core';

@Component({
  selector: 'app-skeleton-loader',
  standalone: true,
  template: `
    <div class="sk-wrap" role="status" aria-live="polite" aria-label="Carregando conteúdo">
      @if (variant === 'dossie') {
        <div class="sk-card">
          <div class="sk-row">
            <span class="sk-box sk-pill"></span>
            <span class="sk-box sk-pill"></span>
            <span class="sk-box sk-pill"></span>
          </div>
          <div class="sk-box sk-title"></div>
          <div class="sk-grid-4">
            <div class="sk-box sk-metric"></div>
            <div class="sk-box sk-metric"></div>
            <div class="sk-box sk-metric"></div>
            <div class="sk-box sk-metric"></div>
          </div>
        </div>
        <div class="sk-card sk-banner"></div>
      } @else {
        <div class="sk-card">
          <div class="sk-row sk-between">
            <span class="sk-box sk-heading"></span>
            <span class="sk-box sk-btn"></span>
          </div>
          <div class="sk-grid-4">
            <div class="sk-box sk-kpi"></div>
            <div class="sk-box sk-kpi"></div>
            <div class="sk-box sk-kpi"></div>
            <div class="sk-box sk-kpi"></div>
          </div>
          <div class="sk-box sk-line"></div>
          <div class="sk-box sk-line"></div>
          <div class="sk-box sk-line sk-short"></div>
        </div>
      }
    </div>
  `,
  styles: [`
    .sk-wrap { display: flex; flex-direction: column; gap: 0.9rem; width: 100%; }
    .sk-card { padding: 1.25rem; border-radius: 12px; background: var(--bg-surface, #0f131c); border: 1px solid var(--border-default, rgba(255,255,255,0.08)); display: flex; flex-direction: column; gap: 0.85rem; }
    .sk-banner { height: 84px; }
    .sk-row { display: flex; gap: 0.5rem; align-items: center; }
    .sk-between { justify-content: space-between; }
    .sk-grid-4 { display: grid; grid-template-columns: repeat(auto-fit, minmax(150px, 1fr)); gap: 0.65rem; }
    .sk-box { position: relative; overflow: hidden; border-radius: 7px; background: rgba(148, 163, 184, 0.11); }
    .sk-box::after {
      content: '';
      position: absolute;
      inset: 0;
      transform: translateX(-100%);
      background: linear-gradient(90deg, transparent, rgba(255, 255, 255, 0.08), transparent);
      animation: skShimmer 1.35s cubic-bezier(0.23, 1, 0.32, 1) infinite;
    }
    .sk-pill { width: 76px; height: 22px; border-radius: 999px; }
    .sk-title { width: min(380px, 75%); height: 30px; }
    .sk-heading { width: min(260px, 60%); height: 22px; }
    .sk-btn { width: 110px; height: 32px; }
    .sk-metric { height: 52px; }
    .sk-kpi { height: 64px; }
    .sk-line { width: 100%; height: 38px; }
    .sk-short { width: 68%; }
    @keyframes skShimmer {
      100% { transform: translateX(100%); }
    }
  `]
})
export class SkeletonLoaderComponent {
  @Input() variant: 'dossie' | 'panel' = 'panel';
}
