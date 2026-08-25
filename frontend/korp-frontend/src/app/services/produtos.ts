import { Service, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

export interface Produto {
  codigo: string;
  descricao: string;
  saldo: number;
}

@Service()
export class ProdutosService {
  private http = inject(HttpClient);
  private readonly apiUrl = 'http://localhost:8080/api/produtos';

  listar(): Observable<Produto[]> {
    return this.http.get<Produto[]>(this.apiUrl);
  }

  criar(produto: { codigo: string; descricao: string; saldo: number }): Observable<Produto> {
    return this.http.post<Produto>(this.apiUrl, produto);
  }
}
