package main

import (
	"net/http"

	"github.com/gin-gonic/gin"
)

type Handlers struct {
	repo *ProdutoRepository
}

func NewHandlers(repo *ProdutoRepository) *Handlers {
	return &Handlers{repo: repo}
}

type criarProdutoInput struct {
	Codigo    string `json:"codigo" binding:"required"`
	Descricao string `json:"descricao" binding:"required"`
	Saldo     int    `json:"saldo" binding:"required,min=0"`
}

func (h *Handlers) CriarProduto(c *gin.Context) {
	var input criarProdutoInput
	if err := c.ShouldBindJSON(&input); err != nil {
		c.JSON(http.StatusBadRequest, gin.H{"erro": err.Error()})
		return
	}

	produto := Produto{Codigo: input.Codigo, Descricao: input.Descricao, Saldo: input.Saldo}
	if err := h.repo.Criar(produto); err != nil {
		c.JSON(http.StatusInternalServerError, gin.H{"erro": "não foi possível criar o produto"})
		return
	}

	c.JSON(http.StatusCreated, produto)
}

func (h *Handlers) ListarProdutos(c *gin.Context) {
	produtos, err := h.repo.Listar()
	if err != nil {
		c.JSON(http.StatusInternalServerError, gin.H{"erro": "erro ao listar produtos"})
		return
	}
	c.JSON(http.StatusOK, produtos)
}

func (h *Handlers) ObterProduto(c *gin.Context) {
	codigo := c.Param("codigo")
	produto, err := h.repo.BuscarPorCodigo(codigo)
	if err != nil {
		c.JSON(http.StatusNotFound, gin.H{"erro": "produto não encontrado"})
		return
	}
	c.JSON(http.StatusOK, produto)
}

func setupRouter(h *Handlers) *gin.Engine {
	r := gin.Default()

	r.Use(func(c *gin.Context) {
		c.Header("Access-Control-Allow-Origin", "*")
		c.Header("Access-Control-Allow-Methods", "GET, POST, OPTIONS")
		c.Header("Access-Control-Allow-Headers", "Content-Type")
		if c.Request.Method == http.MethodOptions {
			c.AbortWithStatus(http.StatusNoContent)
			return
		}
		c.Next()
	})

	api := r.Group("/api/produtos")
	{
		api.POST("", h.CriarProduto)
		api.GET("", h.ListarProdutos)
		api.GET("/:codigo", h.ObterProduto)
	}

	return r
}