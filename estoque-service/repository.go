package main

import (
	"database/sql"
	"errors"
	"time"
)

type Produto struct {
	Codigo    string `json:"codigo"`
	Descricao string `json:"descricao"`
	Saldo     int    `json:"saldo"`
	Version   int    `json:"-"`
}

var ErrSaldoInsuficiente = errors.New("saldo insuficiente")
var ErrProdutoNaoEncontrado = errors.New("produto não encontrado")

type ProdutoRepository struct {
	db *sql.DB
}

func NewProdutoRepository(db *sql.DB) *ProdutoRepository {
	return &ProdutoRepository{db: db}
}

func (r *ProdutoRepository) Criar(p Produto) error {
	_, err := r.db.Exec(
		`INSERT INTO produtos (codigo, descricao, saldo, version) VALUES (?, ?, ?, 0)`,
		p.Codigo, p.Descricao, p.Saldo,
	)
	return err
}

func (r *ProdutoRepository) Listar() ([]Produto, error) {
	rows, err := r.db.Query(`SELECT codigo, descricao, saldo, version FROM produtos`)
	if err != nil {
		return nil, err
	}
	defer rows.Close()

	var produtos []Produto
	for rows.Next() {
		var p Produto
		if err := rows.Scan(&p.Codigo, &p.Descricao, &p.Saldo, &p.Version); err != nil {
			return nil, err
		}
		produtos = append(produtos, p)
	}
	return produtos, nil
}

func (r *ProdutoRepository) buscarPorCodigo(codigo string) (Produto, error) {
	var p Produto
	err := r.db.QueryRow(
		`SELECT codigo, descricao, saldo, version FROM produtos WHERE codigo = ?`, codigo,
	).Scan(&p.Codigo, &p.Descricao, &p.Saldo, &p.Version)

	if err == sql.ErrNoRows {
		return p, ErrProdutoNaoEncontrado
	}
	return p, err
}

func (r *ProdutoRepository) BuscarPorCodigo(codigo string) (Produto, error) {
	return r.buscarPorCodigo(codigo)
}

func (r *ProdutoRepository) DebitarSaldo(codigo string, quantidade int) (int, error) {
	const maxTentativas = 5

	for tentativa := 0; tentativa < maxTentativas; tentativa++ {
		produto, err := r.buscarPorCodigo(codigo)
		if err != nil {
			return 0, err
		}

		if produto.Saldo < quantidade {
			return 0, ErrSaldoInsuficiente
		}

		novoSaldo := produto.Saldo - quantidade

		result, err := r.db.Exec(
			`UPDATE produtos SET saldo = ?, version = version + 1
			 WHERE codigo = ? AND version = ?`,
			novoSaldo, codigo, produto.Version,
		)
		if err != nil {
			return 0, err
		}

		linhasAfetadas, _ := result.RowsAffected()
		if linhasAfetadas == 1 {
			return novoSaldo, nil
		}

		time.Sleep(20 * time.Millisecond)
	}

	return 0, errors.New("conflito de concorrência: não foi possível debitar saldo após múltiplas tentativas")
}