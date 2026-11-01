import { HttpClient, HttpParams, HttpResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';

export const API_BASE = '/api/v1/';

/** Builds query parameters, dropping null/undefined/empty values. */
export function toParams(query?: object | null): HttpParams {
  let params = new HttpParams();
  for (const [key, value] of Object.entries(query ?? {})) {
    if (value === null || value === undefined || value === '') {
      continue;
    }
    params = params.set(key, String(value));
  }
  return params;
}

export function fileNameFrom(disposition: string | null): string | null {
  if (!disposition) {
    return null;
  }
  const encoded = /filename\*=UTF-8''([^;]+)/i.exec(disposition);
  if (encoded) {
    return decodeURIComponent(encoded[1]);
  }
  const plain = /filename="?([^";]+)"?/i.exec(disposition);
  return plain ? plain[1] : null;
}

export interface DownloadedFile {
  blob: Blob;
  fileName: string | null;
}

/** Thin typed wrapper over HttpClient for the versioned API. */
@Injectable({ providedIn: 'root' })
export class Api {
  private readonly http = inject(HttpClient);

  get<T>(path: string, query?: object | null): Observable<T> {
    return this.http.get<T>(API_BASE + path, { params: toParams(query) });
  }

  post<T>(path: string, body: unknown = {}): Observable<T> {
    return this.http.post<T>(API_BASE + path, body);
  }

  put<T>(path: string, body: unknown): Observable<T> {
    return this.http.put<T>(API_BASE + path, body);
  }

  delete(path: string): Observable<void> {
    return this.http.delete<void>(API_BASE + path);
  }

  upload<T>(path: string, file: File): Observable<T> {
    const form = new FormData();
    form.append('file', file, file.name);
    return this.http.put<T>(API_BASE + path, form);
  }

  file(path: string, query?: object | null): Observable<DownloadedFile> {
    return this.http
      .get(API_BASE + path, { params: toParams(query), responseType: 'blob', observe: 'response' })
      .pipe(
        map((response: HttpResponse<Blob>) => ({
          blob: response.body ?? new Blob(),
          fileName: fileNameFrom(response.headers.get('Content-Disposition')),
        })),
      );
  }
}

/** Saves a downloaded file (files need the bearer token, so plain links cannot be used). */
export function saveFile(file: DownloadedFile, fallbackName: string): void {
  const url = URL.createObjectURL(file.blob);
  const anchor = document.createElement('a');
  anchor.href = url;
  anchor.download = file.fileName ?? fallbackName;
  anchor.click();
  setTimeout(() => URL.revokeObjectURL(url), 60_000);
}

/** Opens a downloaded file (e.g. an invoice PDF) in a new browser tab. */
export function openFile(file: DownloadedFile): void {
  const url = URL.createObjectURL(file.blob);
  window.open(url, '_blank');
  setTimeout(() => URL.revokeObjectURL(url), 300_000);
}
