package main

import (
	"context"
	"errors"

	pb "estoque-service/pb"
)

type grpcServer struct {
	pb.UnimplementedEstoqueServiceServer
	repo *ProdutoRepository
}

func NewGrpcServer(repo *ProdutoRepository) *grpcServer {
	return &grpcServer{repo: repo}
}

func (s *grpcServer) ObterProduto(ctx context.Context, req *pb.ObterProdutoRequest) (*pb.ProdutoResponse, error) {
	p, err := s.repo.BuscarPorCodigo(req.Codigo)
	if err != nil {
		return nil, err
	}
	return &pb.ProdutoResponse{
		Codigo:    p.Codigo,
		Descricao: p.Descricao,
		Saldo:     int32(p.Saldo),
	}, nil
}

func (s *grpcServer) DebitarSaldo(ctx context.Context, req *pb.DebitarSaldoRequest) (*pb.DebitarSaldoResponse, error) {
	if req.SimularFalha {
		return nil, errors.New("falha simulada no serviço de estoque")
	}

	novoSaldo, err := s.repo.DebitarSaldo(req.Codigo, int(req.Quantidade))
	if err != nil {
		if errors.Is(err, ErrSaldoInsuficiente) {
			return &pb.DebitarSaldoResponse{Sucesso: false, Mensagem: "saldo insuficiente"}, nil
		}
		return nil, err
	}

	return &pb.DebitarSaldoResponse{
		Sucesso:   true,
		NovoSaldo: int32(novoSaldo),
		Mensagem:  "saldo debitado com sucesso",
	}, nil
}