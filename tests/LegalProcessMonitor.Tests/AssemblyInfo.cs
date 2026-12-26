using Xunit;

// Os testes de integração com WebApplicationFactory compartilham o mesmo arquivo SQLite local.
// Desabilitar paralelização evita contenção de lock (busy_timeout de 30s) e falhas intermitentes no CI.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
