# Template — Política de Privacidade & LGPD (LexFerreira)

> **Aviso:** Este arquivo é um rascunho técnico inicial e **deve ser revisado por advogado/DPO** antes de uso comercial.

1. **Minimização de Dados:** A plataforma armazena apenas os dados estritamente necessários para operação do workspace (cadastro de usuários, contatos, lançamentos e registros de auditoria).
2. **Segurança da Informação:**
   - Senhas protegidas com **PBKDF2-SHA256** (100.000 iterações + salt único).
   - Autenticação via **JWT assinado** com isolamento estrito por `tenant_id` (prevenção de IDOR).
   - **Status Links** e **API Keys** armazenados exclusivamente como hash **SHA-256** (nunca em texto puro), com revogação imediata.
   - Trilha de auditoria de prazos protegida por **imutabilidade append-only** no banco.
3. **Assistente com Fontes:** Consultas assistidas são restritas aos dados do próprio workspace, sem uso de dados de clientes para treinamento externo.
4. **Direitos do Titular:** Solicitações de acesso, correção ou exclusão (exceto registros legalmente sujeitos a guarda/auditoria) devem ser atendidas pelo controlador (escritório usuário) com suporte do operador da plataforma.
