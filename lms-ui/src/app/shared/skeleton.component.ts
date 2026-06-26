import { Component, Input } from '@angular/core';

@Component({
  selector: 'app-skeleton',
  standalone: true,
  templateUrl: './skeleton.component.html',
  styleUrl: './skeleton.component.scss',
})
export class SkeletonComponent {
  @Input() type: 'stat-grid' | 'table' | 'cards' = 'table';
  @Input() rows = 5;
  @Input() cols = 5;

  items(n: number) { return Array.from({ length: n }, (_, i) => i); }
}
