import { Component, inject, signal, OnInit } from '@angular/core';
import { ReactiveFormsModule, FormBuilder, Validators } from '@angular/forms';
import { NotasFiscaisService, NotaFiscal, ItemNota } from '../services/notas-fiscais';

@Component({
  selector: 'app-notas-fiscais',
  imports: [ReactiveFormsModule],
  styleUrl: './notas-fiscais.scss',
  templateUrl: './notas-fiscais.html',
})
export class NotasFiscais implements OnInit {
  private service = inject(NotasFiscaisService);
  private fb = inject(FormBuilder);

  notas = signal<NotaFiscal[]>([]);
  carregando = signal(false);
  erro = signal<string | null>(null);
  enviando = signal(false);
  imprimindoId = signal<number | null>(null);
  mensagemImpressao = signal<string | null>(null);

  itemForm = this.fb.group({
    codigoProduto: ['', Validators.required],
    quantidade: [1, [Validators.required, Validators.min(1)]],
  });

  itensNota = signal<ItemNota[]>([]);

  ngOnInit() {
    this.carregarNotas();
  }

  carregarNotas() {
    this.carregando.set(true);
    this.service.listar().subscribe({
      next: (dados) => { this.notas.set(dados); this.carregando.set(false); },
      error: () => { this.erro.set('Não foi possível carregar as notas'); this.carregando.set(false); }
    });
  }

  adicionarItem() {
    if (this.itemForm.invalid) return;
    const valor = this.itemForm.getRawValue();
    this.itensNota.update(lista => [...lista, {
      codigoProduto: valor.codigoProduto!,
      quantidade: valor.quantidade!
    }]);
    this.itemForm.reset({ quantidade: 1 });
  }

  removerItem(index: number) {
    this.itensNota.update(lista => lista.filter((_, i) => i !== index));
  }

  criarNota() {
    if (this.itensNota().length === 0) return;
    this.enviando.set(true);
    this.service.criar(this.itensNota()).subscribe({
      next: () => {
        this.itensNota.set([]);
        this.enviando.set(false);
        this.carregarNotas();
      },
      error: () => {
        this.erro.set('Não foi possível criar a nota');
        this.enviando.set(false);
      }
    });
  }

  imprimir(id: number) {
    this.imprimindoId.set(id);
    this.mensagemImpressao.set(null);
    this.service.imprimir(id).subscribe({
      next: () => {
        this.imprimindoId.set(null);
        this.mensagemImpressao.set('Nota impressa com sucesso!');
        this.carregarNotas();
      },
      error: (err) => {
        this.imprimindoId.set(null);
        const msg = err?.error?.erro || 'Erro ao imprimir a nota';
        this.mensagemImpressao.set(msg);
      }
    });
  }
}
