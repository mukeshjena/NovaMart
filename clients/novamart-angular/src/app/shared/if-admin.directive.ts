import { Directive, TemplateRef, ViewContainerRef, effect, inject } from '@angular/core';
import { AuthService } from '../core/auth.service';

// STRUCTURAL DIRECTIVE: adds or removes a piece of the page. Use as *appIfAdmin.
@Directive({ selector: '[appIfAdmin]' })
export class IfAdminDirective {
  constructor() {
    const template = inject(TemplateRef);
    const container = inject(ViewContainerRef);
    const auth = inject(AuthService);

    effect(() => {
      container.clear();
      if (auth.isAdmin()) container.createEmbeddedView(template);
    });
  }
}
