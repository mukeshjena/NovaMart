import { DatePipe } from '@angular/common';
import { HttpClient, httpResource } from '@angular/common/http';
import { Component, inject } from '@angular/core';
import { Session } from '../core/models';

@Component({
  selector: 'app-sessions',
  imports: [DatePipe],
  template: `
    <h2>Where you are signed in</h2>
    @if (sessions.isLoading()) { <p>Loading...</p> }
    @if (sessions.error()) { <p class="error">Could not load sessions.</p> }
    @if (sessions.hasValue()) {
      <table>
        @for (s of sessions.value(); track s.sessionId) {
          <tr>
            <td>{{ s.device }}</td><td>{{ s.ipAddress }}</td><td>{{ s.signedInUtc | date: 'medium' }}</td>
            <td>@if (s.current) { This device } @else { <button (click)="end(s.sessionId)">Log out</button> }</td>
          </tr>
        }
      </table>
    }`,
})
export class Sessions {
  private readonly http = inject(HttpClient);
  // httpResource: a GET request exposed as signals (value, isLoading, error).
  readonly sessions = httpResource<Session[]>(() => '/api/auth/sessions');

  end(id: string) {
    this.http.delete(`/api/auth/sessions/${id}`).subscribe(() => this.sessions.reload());
  }
}
