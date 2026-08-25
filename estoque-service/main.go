package main

import (
	"log"
	"net"

	pb "estoque-service/pb"
	"google.golang.org/grpc"
)

func main() {
	db := setupDB("./estoque.db")
	defer db.Close()

	repo := NewProdutoRepository(db)

	// --- Servidor gRPC (porta 50051) - consumido pelo Faturamento (C#) ---
	go func() {
		lis, err := net.Listen("tcp", ":50051")
		if err != nil {
			log.Fatalf("falha ao escutar porta gRPC: %v", err)
		}
		grpcSrv := grpc.NewServer()
		pb.RegisterEstoqueServiceServer(grpcSrv, NewGrpcServer(repo))
		log.Println("Serviço de Estoque (gRPC) rodando em :50051")
		if err := grpcSrv.Serve(lis); err != nil {
			log.Fatalf("erro no servidor gRPC: %v", err)
		}
	}()

	// --- Servidor REST (porta 8080) - consumido pelo Angular ---
	handlers := NewHandlers(repo)
	router := setupRouter(handlers)
	log.Println("Serviço de Estoque (REST) rodando em :8080")
	if err := router.Run(":8080"); err != nil {
		log.Fatalf("erro no servidor REST: %v", err)
	}
}