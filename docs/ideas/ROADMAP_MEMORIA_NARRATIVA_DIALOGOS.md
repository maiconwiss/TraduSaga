# TraduSaga — Memória narrativa e contexto de diálogos por jogo

> Proposta técnica para o fluxo de diálogos e textos narrativos reconhecidos na tela e exibidos no overlay. O objetivo não é transformar o TraduSaga em um tradutor genérico de menus ou de toda a interface do jogo.

## 1. Objetivo

Em RPGs, uma fala curta pode depender de diálogos anteriores. Nomes, títulos, pronomes, locais, relações entre personagens e eventos recorrentes perdem consistência quando cada captura é traduzida isoladamente.

A proposta é adicionar memória local organizada por jogo para:
- reutilizar traduções idênticas;
- manter consistência de nomes próprios e termos recorrentes;
- disponibilizar contexto narrativo recente quando necessário;
- guardar histórico consultável sem carregar tudo na RAM;
- permitir correções do jogador;
- reduzir chamadas repetidas a provedores, sem tornar a tradução dependente de IA.

## 2. Escopo e princípios

**Dentro do escopo:** diálogos e textos narrativos capturados pelo OCR e apresentados no overlay; memória, glossário e histórico por jogo; persistência assíncrona.

**Fora do escopo:** tradução genérica de menus/HUD; alteração de arquivos ou processos dos jogos; identificação automática de personagens/cenas sem sinais confiáveis; envio automático do histórico completo a serviços externos.

Princípios:
1. Local-first: dados de memória permanecem no computador.
2. Incremental: começar pelo cache exato, não por IA ou banco vetorial.
3. Não bloquear captura, OCR, tradução nem atualização do overlay.
4. Consultar contexto seletivamente; nunca carregar todo o histórico para cada fala.
5. Correspondência aproximada não deve substituir automaticamente uma tradução.
6. Respeitar as permissões e o consentimento já existentes para provedores externos.

## 3. Armazenamento por jogo

Guardar os dados em uma pasta de dados do usuário, e não na instalação do jogo nem junto aos arquivos originais:

```text
%LOCALAPPDATA%/TraduSaga/
  Global/
    settings.json
  Games/
    <GameId>/
      game.json
      memory.db
      exports/
```

O `GameId` deve ser estável e independente do nome exibido. `game.json` pode conter metadados não sensíveis, como nome, idiomas e versão do esquema. O banco SQLite armazena diálogos, traduções, glossário e correções.

A seleção manual de perfil é um bom ponto de partida. Detecção automática pode ser avaliada depois; não depender somente do título da janela, que pode mudar, ser localizado ou ser compartilhado por jogos diferentes.

## 4. Persistência com SQLite

SQLite é adequado para histórico local: não exige serviço externo, oferece índices e consultas pontuais e mantém os dados em um único arquivo por jogo.

Modelo conceitual inicial:
- **DialogueEntry:** texto original, versão normalizada/hash, idioma, data, sessão e metadados disponíveis.
- **Translation:** referência ao diálogo, idioma de destino, texto traduzido, provedor, data, versão e indicação de correção manual.
- **GlossaryTerm:** termo original, tradução preferida, idioma, escopo (jogo/global), observação e origem.
- **DialogueContext:** relações opcionais com falas anteriores; personagem/local/cena somente quando confiáveis.
- **UserCorrection:** texto original, tradução corrigida, data e estado.

Os nomes são conceitos, não um esquema definitivo. O banco deve ter versão e migrações testadas.

## 5. Fluxo proposto

1. OCR reconhece o texto da região acompanhada pelo overlay.
2. Normalização controla espaços, quebras de linha e caracteres, preservando o texto original.
3. Consulta o cache por jogo, par de idiomas e hash/texto normalizado.
4. Se encontrar correspondência exata válida, reutiliza a tradução.
5. Se não encontrar, chama o provedor selecionado, respeitando consentimento e configurações.
6. Atualiza o overlay sem esperar pela persistência.
7. Grava original, tradução e metadados em uma fila assíncrona.
8. Atualiza o contexto recente e o glossário quando aplicável.

A chave do cache deve incluir no mínimo jogo, idioma de origem, idioma de destino e texto normalizado. Considerar também provedor e versão/configuração quando afetarem a validade da tradução.

## 6. Desempenho e confiabilidade

Milhares de diálogos não precisam ficar na RAM. Consultar SQLite por índice e manter somente um cache pequeno dos textos recentes.

Recomendações:
- índices por hash/texto normalizado, idiomas e data;
- fila de escrita em background, com limite e backpressure;
- transações em lote quando apropriado;
- WAL após validar o padrão de acesso;
- limites configuráveis e tratamento de banco cheio/corrompido;
- encerramento ordenado da fila ao fechar o aplicativo;
- cancelamento e descarte correto de conexões e recursos;
- política de retenção configurável, sem apagar dados silenciosamente.

Tamanho depende do jogo, texto, metadados e índices: medir com dados reais antes de prometer limites. Se o banco falhar, o TraduSaga deve continuar traduzindo pelo fluxo normal. Consulta de memória nunca pode impedir a exibição de uma tradução nova.

## 7. Três níveis de memória

**Nível 1 — Cache persistente exato (primeira entrega)**
- Reutiliza traduções idênticas para o mesmo jogo e par de idiomas.
- Não reutiliza resultados quando jogo, idiomas ou parâmetros relevantes forem diferentes.

**Nível 2 — Contexto recente**
- Janela pequena das falas relevantes da sessão (por exemplo, começar testando 5–15 entradas).
- Ajuda com pronomes, referências e respostas curtas.
- Preserva ordem e limites entre falas; deve ser configurável e desativável.

**Nível 3 — Histórico consultável**
- Mantém o histórico completo localmente.
- Consultas pontuais por texto, hash, termos e metadados.
- Não carrega o histórico inteiro na RAM nem o anexa automaticamente a cada tradução.

## 8. Contexto narrativo e glossário

Uma evolução possível é um `NarrativeContextService` que monte um pacote pequeno e relevante para a fala atual:
- últimas falas da sessão;
- termos do glossário relacionados ao texto;
- traduções anteriores exatas;
- personagem, local ou capítulo somente quando identificados com confiança.

Esse serviço deve ser independente do cache. A primeira versão não precisa de embeddings, banco vetorial ou IA. Busca exata e termos indexados permitem validar a utilidade inicial.

O glossário por jogo pode preservar nomes de personagens, facções, locais, habilidades, itens, títulos e termos próprios do universo. Diferenciar sugestões automáticas de traduções confirmadas pelo jogador. Correções manuais têm prioridade e devem ser editáveis/exportáveis. Evitar substituição ingênua de substrings; considerar limites de palavra, idioma e contexto.

Se futuramente houver integração com IA, enviar apenas o contexto mínimo e somente conforme consentimento explícito. Nunca enviar o histórico inteiro por padrão.

## 9. Correções do jogador

Permitir corrigir uma tradução e associar a correção ao texto original. A correção pode atualizar o resultado daquele diálogo, sugerir um termo para o glossário e ser marcada como manual. Preservar proveniência e histórico de alterações para permitir auditoria e reversão; não sobrescrever silenciosamente a tradução original.

## 10. Overlay e captura: pontos a validar

A proposta deve se integrar ao texto que já chega ao overlay dedicado, sem exigir interpretação de menus ou de toda a tela.

Validar no fluxo real:
- a captura usa região fixa ou selecionável?
- uma captura pode conter mais de uma fala/personagem?
- o OCR preserva quebras de linha e separação entre falas?
- existe sinal confiável para mudança de cena, jogo ou sessão?

Não presumir identificação perfeita de personagem ou segmentação. Quando não houver informação confiável, salvar somente o texto e os metadados disponíveis.

## 11. Arquitetura e integração

Antes de implementar, mapear o fluxo real existente entre captura, OCR, normalização, provedor e overlay, e reutilizar abstrações já presentes. Componentes conceituais possíveis:
- `GameProfileService`: seleção e identificação do perfil;
- `TranslationRepository`: cache e histórico;
- `GameMemoryService`: coordenação da memória por jogo;
- `NarrativeContextService`: contexto recente e relevante;
- `GlossaryService`: glossário e correções.

Checklist técnico para revisão durante a implementação:
- async/await, cancelamento e filas com backpressure;
- limites de concorrência;
- ciclo de vida e descarte de recursos OCR/OpenCV;
- inscrição/desinscrição de eventos em ViewModels;
- extensibilidade dos provedores sem refatoração ampla desnecessária;
- testes de normalização, cache, persistência, migração e falhas.

Esta lista não afirma que todos esses pontos sejam defeitos confirmados no código atual; devem ser verificados no repositório antes de qualquer mudança.

## 12. Privacidade e segurança

- Armazenar dados na pasta do usuário, separados por jogo.
- Não guardar chaves de API no banco de memória.
- Não registrar tokens, segredos ou conteúdo sensível em logs.
- Respeitar consentimento por provedor e informar quando texto sair do computador.
- Permitir exportar e apagar os dados de um jogo.
- Validar entradas e limitar tamanho de texto/metadados.
- Fazer migrações transacionais e prever recuperação.
- Tratar texto do jogo como dado não confiável, nunca como instrução executável.

## 13. Roadmap incremental

### Fase 0 — Validar o fluxo atual
- Mapear captura, OCR, normalização, tradução e overlay.
- Definir ponto seguro para consulta e persistência.
- Definir seleção/identificação do perfil.
- Medir latência e comportamento atuais.

### Fase 1 — Cache persistente por jogo
- SQLite versionado.
- Chave por jogo, idiomas e texto normalizado.
- Consulta exata antes do provedor.
- Persistência em background.
- Testes de falha do banco e encerramento.

### Fase 2 — Glossário e correções
- Glossário por jogo.
- Correções manuais com proveniência.
- Importação/exportação.

### Fase 3 — Contexto recente
- Janela pequena de diálogos.
- Regras de segmentação e limpeza.
- Medir qualidade, latência e custo; manter recurso desativável.

### Fase 4 — Histórico consultável
- Busca local.
- Visualização, exportação e exclusão por jogo.
- Política de retenção configurável.

### Fase 5 — Recursos avançados
- Contexto narrativo enriquecido;
- integração opcional com IA;
- identificação assistida de personagens/cenas, se houver sinais confiáveis;
- métricas de qualidade e consistência.

## 14. Critérios de aceitação

- Memória isolada por jogo e par de idiomas.
- Correspondência exata válida pode ser reutilizada sem chamar o provedor.
- Falha ou ausência do SQLite não impede tradução normal.
- Persistência não bloqueia atualização do overlay.
- Histórico não é carregado integralmente na RAM.
- Nenhum texto sai do computador fora do fluxo autorizado pelo usuário.
- Usuário consegue identificar, exportar e apagar os dados por jogo.
- Testes cobrem normalização, chaves, idiomas, concorrência, cancelamento, migração e recuperação.

## 15. Métricas

Acompanhar taxa de acerto do cache, latência adicional da consulta, tempo OCR→overlay, tamanho do banco por jogo, falhas de persistência, frequência de correções e consistência terminológica.

## 16. Decisões em aberto

1. Como o jogador selecionará/identificará cada jogo?
2. A captura do diálogo é sempre uma região fixa ou variável?
3. Como o OCR representa múltiplas falas e quebras de linha?
4. Qual política de retenção é adequada?
5. Contexto recente será somente local ou poderá ser enviado ao provedor com consentimento explícito?
6. Qual formato de exportação/importação será útil?

## Recomendação

Começar pela **Fase 1: cache persistente SQLite por jogo**, sem IA, embeddings, banco vetorial ou detecção complexa de personagens. É a menor mudança que entrega benefício imediato, reduz chamadas repetidas e cria base para glossário, correções e contexto narrativo. Avançar somente após medir o ganho real no fluxo de diálogos do overlay.
