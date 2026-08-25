package main

import (
	"database/sql"
	"log"

	_ "github.com/mattn/go-sqlite3"
)

func setupDB(path string) *sql.DB {
	db, err := sql.Open("sqlite3", path)
	if err != nil {
		log.Fatalf("erro abrindo sqlite: %v", err)
	}

	schema := `
	CREATE TABLE IF NOT EXISTS produtos (
		codigo    TEXT PRIMARY KEY,
		descricao TEXT NOT NULL,
		saldo     INTEGER NOT NULL,
		version   INTEGER NOT NULL DEFAULT 0
	);`

	if _, err := db.Exec(schema); err != nil {
		log.Fatalf("erro criando schema: %v", err)
	}

	return db
}