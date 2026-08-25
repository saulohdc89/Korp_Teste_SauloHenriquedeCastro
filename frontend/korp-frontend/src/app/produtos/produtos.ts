import { Component, inject, signal, OnInit } from '@angular/core';
import { ReactiveFormsModule, FormBuilder, Validators } from '@angular/forms';
import { ProdutosService, Produto } from '../services/produtos';

@Component({
  selector: 'app-produtos',
  imports: [ReactiveFormsModule],
  styleUrl: './produtos.scss',
  templateUrl: './produtos.html',
})
export class Produtos implements OnInit {
  private produtosService = inject(ProdutosService);
  private fb = inject(FormBuilder);

  produtos = signal<Produto[]>([]);
  carregando = signal(false);
  erro = signal<string | null>(null);
  enviando = signal(false);

  form = this.fb.group({
    codigo: ['', Validators.required],
    descricao: ['', Validators.required],
    saldo: [0, [Validators.required, Validators.min(0)]],
  });

  ngOnInit() {
    this.carregarProdutos();
  }

  carregarProdutos() {
    this.carregando.set(true);
    this.erro.set(null);
    this.produtosService.listar().subscribe({
      next: (dados) => { this.produtos.set(dados); this.carregando.set(false); },
      error: () => { this.erro.set('Não foi possível carregar os produtos'); this.carregando.set(false); }
    });
  }

  criarProduto() {
    if (this.form.invalid) return;

    this.enviando.set(true);
    this.produtosService.criar(this.form.getRawValue() as any).subscribe({
      next: () => {
        this.form.reset({ saldo: 0 });
        this.enviando.set(false);
        this.carregarProdutos();
      },
      error: () => {
        this.erro.set('Não foi possível criar o produto');
        this.enviando.set(false);
      }
    });
  }
}
