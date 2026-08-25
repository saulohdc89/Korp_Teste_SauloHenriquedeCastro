# Estágio 1: build - contém o compilador Go e todas as dependências
FROM golang:1.26-bookworm AS build

WORKDIR /app

# Copia primeiro só os arquivos de dependência (aproveita cache do Docker
# se o código mudar mas as dependências não)
COPY estoque-service/go.mod estoque-service/go.sum ./
RUN go mod download

# Copia o resto do código-fonte
COPY estoque-service/ ./

# CGO_ENABLED=1 é necessário aqui porque o driver go-sqlite3 usa CGO
# (ele "embrulha" a biblioteca C do SQLite)
RUN CGO_ENABLED=1 GOOS=linux go build -o /estoque-service .

# Estágio 2: imagem final - só o binário compilado, sem ferramentas de build
FROM debian:bookworm-slim

WORKDIR /app

COPY --from=build /estoque-service .

EXPOSE 8080 50051

CMD ["./estoque-service"]