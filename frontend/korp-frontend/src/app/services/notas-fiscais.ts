import { Service, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

export interface ItemNota { codigoProduto: string; quantidade: number; }
export interface NotaFiscal {
  id: number; numero: number; status: string; criadaEm: string;
  itens: (ItemNota & { id: number; notaFiscalId: number })[];
}

@Service()
export class NotasFiscaisService {
  private http = inject(HttpClient);
  private readonly apiUrl = 'http://localhost:5063/api/notas';

  listar(): Observable<NotaFiscal[]> {
    return this.http.get<NotaFiscal[]>(this.apiUrl);
  }

  criar(itens: ItemNota[]): Observable<any> {
    return this.http.post(this.apiUrl, { itens });
  }

  imprimir(id: number, simularFalha = false): Observable<any> {
    const url = `${this.apiUrl}/${id}/imprimir?simularFalha=${simularFalha}`;
    return this.http.post(url, {}, {
      headers: { 'Idempotency-Key': crypto.randomUUID() }
    });
  }
}
