# Arquitetura do TraduSaga

Este documento descreve o estado observado no código-fonte, não uma arquitetura futura. Ele foi preparado para o issue [#40](https://github.com/maiconwiss/TraduSaga/issues/40). As referências a arquivos e projetos permitem conferir cada afirmação; riscos abaixo são hipóteses de manutenção a confirmar com testes antes de qualquer refatoração.

## Visão dos projetos

O aplicativo é um desktop Windows WPF em .NET 8. O projeto `TraduSaga` é o executável e composition root. Os demais projetos agrupam processamento, adaptadores e suporte:

| Projeto | Responsabilidade observada | Depende de |
| --- | --- | --- |
| `TraduSaga` | WPF, views/ViewModels, overlay, configuração da aplicação, registro e criação do container DI, captura de tela, hotkeys, entrada de controle e implementação de `ConfigurationStorage` | `TraduSaga.Processing` |
| `TraduSaga.Processing` | Orquestra captura contínua e pontual, seleção de resultado OCR, estabilização/validação, consentimento, tradução, cache, overlay via mediator e TTS | `TraduSaga.OCR`, `TraduSaga.Translation`, `TraduSaga.TTS` |
| `TraduSaga.OCR` | Contrato e implementações de OCR, configuração de engines, integração Windows OCR e processamento de imagem com OpenCV | `TraduSaga.Infrastructure` |
| `TraduSaga.Translation` | Contrato e provedores Google, DeepL e Yandex | `TraduSaga.Infrastructure` |
| `TraduSaga.TTS` | Seleção e engines de síntese de fala, incluindo Windows Speech | `TraduSaga.Infrastructure`, `TraduSaga.Utils` |
| `TraduSaga.Infrastructure` | Serviços compartilhados de idioma, proteção/armazenamento de segredos e predição de texto | `TraduSaga.Utils` |
| `TraduSaga.Utils` | Utilitários compartilhados, HTTP e extensão de registro de `ConfigurationStorage` | Nenhuma referência a outro projeto da solução |

Referências de projeto lidas dos `.csproj`:

```mermaid
flowchart LR
    App[TraduSaga]
    Proc[TraduSaga.Processing]
    OCR[TraduSaga.OCR]
    Tr[TraduSaga.Translation]
    TTS[TraduSaga.TTS]
    Infra[TraduSaga.Infrastructure]
    Utils[TraduSaga.Utils]
    App --> Proc
    Proc --> OCR
    Proc --> Tr
    Proc --> TTS
    OCR --> Infra
    Tr --> Infra
    TTS --> Infra
    TTS --> Utils
    Infra --> Utils
```

`ConfigurationStorage` é implementado em `src/TraduSaga/Configuration/ConfigurationStorage.cs`. A extensão `AddConfigurationStorage` que o registra está em `src/TraduSaga/Utils/ServiceCollectionExtensions.cs`, no projeto principal; ela não pertence ao assembly `TraduSaga.Utils`.

## Fluxo de diálogo

1. `App.xaml.cs` configura o `ServiceCollection`, carrega configuração e abre `ChatWindowViewModel`.
2. `ChatWindowModel.StartTranslation()` chama `IProcessingService.StartProcessing()`; a captura concreta é criada por `ScreenCapturerFactory` (`ICapturerFactory`), que usa os capturadores Windows disponíveis.
3. `TranslationProcessingService` seleciona engines por `OcrEnginesFactory`. Engines OCR transformam os bytes capturados em linhas reconhecidas.
4. `TextDetectionProvider` separa a área do interlocutor quando configurada, normaliza o texto e calcula uma previsão de validade. `TranslationProcessingService` compara resultados de OCR, acompanha candidatos progressivos e escolhe texto estabilizado antes de traduzir.
5. Antes de enviar texto ao provedor selecionado, `IProviderConsentService` verifica a decisão específica daquele provedor. A tradução pode usar Google, DeepL ou Yandex por HTTP. O texto reconhecido e os idiomas saem do dispositivo apenas quando o fluxo chega ao provedor após a autorização exigida.
6. `TranslationOutputPipeline` prepara a apresentação; `IChatTextMediator` encaminha texto e tradução para `ChatWindowViewModel`/`ChatWindowModel`, que alimentam a janela de overlay. Se TTS estiver habilitado, `ITTSEngine` fala o texto publicado.

```mermaid
sequenceDiagram
    participant App as App / ChatWindowModel
    participant P as TranslationProcessingService
    participant C as ScreenCapturerFactory
    participant O as OcrEnginesFactory / IOCREngine
    participant D as TextDetectionProvider
    participant Consent as IProviderConsentService
    participant T as ITranslator
    participant UI as IChatTextMediator / overlay
    participant Speech as ITTSEngine
    App->>P: iniciar captura e processamento
    P->>C: criar capturador
    loop enquanto a captura estiver ativa
        P->>C: capturar tela/área
        P->>O: obter linhas OCR
        O-->>P: linhas reconhecidas
        P->>D: filtrar, normalizar e validar candidato
        D-->>P: texto e pontuação
        P->>Consent: verificar autorização do provedor
        Consent-->>P: permitido ou não permitido
        opt autorização concedida
            P->>T: traduzir texto estabilizado (rede externa)
            T-->>P: tradução
            P->>UI: publicar original/tradução
            opt TTS habilitado
                P->>Speech: falar texto publicado
            end
        end
    end
```

O fluxo pontual usa `ProcessOnce(captureArea)` no mesmo serviço e segue a captura/OCR/tradução para uma área fornecida. A sequência não implica que a tradução seja sempre exibida: consentimento ausente, texto inválido ou erro do provedor podem encerrar aquela tentativa.

## Simulação do processo de tradução

Este mapa acompanha o que o jogador percebe e o que o aplicativo decide durante uma sessão. O ciclo de captura é intencionalmente contínuo enquanto a tradução estiver ligada; o jogador pode encerrá-lo a qualquer momento. Os nomes e falas abaixo usam cenários cobertos pelo teste de integração `StableDialoguePipelineTests`; as observações de quadro são exemplos didáticos, não uma gravação de um jogo real.

```mermaid
flowchart TD
    Start[Jogador inicia tradução] --> Active{Sessão ativa?}
    Stop[Jogador encerra tradução] --> End[Fim da sessão e liberação do capturador]
    Active -- Não --> End
    Active -- Sim --> Wait[Esperar o intervalo do ciclo]
    Wait --> Capacity{Menos de 4 traduções em voo?}
    Capacity -- Não, aguardar vaga --> Wait
    Capacity -- Sim --> Capture[Capturar a área da tela]
    Capture --> CaptureOK{Captura funcionou?}
    CaptureOK -- Não após tentativas locais --> Recreate[Descartar e recriar capturador]
    Recreate --> FactoryOK{Fábrica criou capturador?}
    FactoryOK -- Não --> End
    FactoryOK -- Sim, sem limite externo de recuperação --> Active
    CaptureOK -- Sim --> OCR[OCR primário; outros engines quando necessário]
    OCR --> Valid{Texto candidato válido?}
    Valid -- Não, repetido ou inválido --> Active
    Valid -- Sim --> Stable{Candidato confirmado?}
    Stable -- Não, ainda pode crescer --> Active
    Stable -- Sim --> Cached{Duplicata no cache?}
    Cached -- Sim --> Active
    Cached -- Não --> Consent{Consentimento concedido para o provedor?}
    Consent -- Não, negado ou cancelado --> Active
    Consent -- Sim --> Translate[Traduzir com timeout HTTP e tentativas limitadas]
    Translate --> TranslationOK{Recebeu tradução útil?}
    TranslationOK -- Não após tentativas --> Error[Registrar/exibir falha]
    Error --> Active
    TranslationOK -- Sim --> Overlay[Publicar tradução e falante no overlay]
    Overlay --> TTS{TTS habilitado?}
    TTS -- Sim --> Speak[Ler tradução]
    TTS -- Não --> Active
    Speak --> Active
    Active -. O usuário pode parar a qualquer ciclo .-> Stop
```

### Temporizadores e limites observados

| Parte | Intervalo/limite no código | O que limita |
| --- | --- | --- |
| Primeiro ciclo contínuo | 0 ms de espera inicial (`IterationType.None`) | A primeira captura começa sem pausa de polling configurada. |
| Ciclos seguintes | 115 ms (curto), 320 ms (completo) ou 620 ms (texto sequencial) | Intervalo entre passagens do loop, escolhido pelo estado da iteração anterior. Não é um número máximo de quadros. |
| Candidato progressivo | No máximo 10 s desde a primeira observação | Se não confirmar antes, confirma o candidato pendente ao atingir o limite. O loop reduz a espera para o tempo restante. |
| Captura Direct3D/DXGI | 5 tentativas por chamada; 250 ms entre tentativas; cada aquisição de quadro espera até 100 ms | Limite local de uma chamada de captura. É o capturador preferido no modo contínuo; se sua inicialização falhar, a fábrica tenta BitBlt. |
| Captura BitBlt | 3 tentativas por chamada; 300 ms entre tentativas | Limite local de uma chamada. GDI não define timeout por tentativa neste código. |
| Recuperação após falha persistente de captura | Sem limite de recriações no loop externo | O catch descarta e pede outro capturador; a próxima espera usa o intervalo normal de polling (115/320/620 ms conforme estado anterior). Se a fábrica continuar inicializando um capturador que falha ao capturar, a sessão pode repetir isso indefinidamente. O fallback DXGI para BitBlt ocorre se a inicialização falha, não após uma falha durante captura. |
| Engines OCR | 1 engine primário por quadro e engines adicionais configurados nas checagens completas; sem timeout explícito no `Task.WaitAll` | O total depende das configurações. São análises do quadro, não tentativas de captura repetidas; um engine que não retorna pode deixar esta passagem aguardando indefinidamente. |
| Traduções simultâneas | No máximo 4 tarefas | Ao chegar a 4, o serviço para de capturar quadros novos até abrir uma vaga; continua acordando conforme o intervalo do ciclo. |
| Requisição HTTP | 20 s por request, incluindo leitura da resposta | O Google pode chamar dois endpoints sequencialmente dentro de uma tentativa de tradução. |
| Tentativas do provedor | Até 3 falhas `TranslationException` por chamada; 700 ms entre as tentativas | Cada provedor registra um único container. Na terceira falha a chamada termina; esse container fica bloqueado por 15 min, mas uma chamada futura restaura o primário e pode iniciar outra sequência de até 3 falhas. |
| Google por fala | Até 3 tentativas do provedor x 2 endpoints por tentativa (até 6 requests); pior caso nominal ~121,4 s | Cada request pode levar 20 s; há dois intervalos entre tentativas de 700 ms. Uma resposta útil encerra antes. |
| DeepL/Yandex por fala | Até 3 requests; pior caso nominal ~61,4 s | Um request por tentativa e dois intervalos entre tentativas de 700 ms. Erros que não sejam `TranslationException` são propagados sem nova tentativa. |
| Tradução pontual (`ProcessOnce`) | Uma captura; OCR aguarda todas as engines sem timeout; espera pela tarefa de tradução no máximo 10 s | `Task.Wait(10 s)` não cancela a tarefa pendente; ela pode continuar em segundo plano. |
| Parada com request de tradução em voo | Não há token de cancelamento passado ao provedor HTTP | A sessão para e o resultado tardio não é publicado, mas o request já iniciado pode continuar até completar ou atingir seus limites. |

Os piores tempos nominais de tradução multiplicam timeouts configurados; não incluem overhead de sistema. O serviço contínuo não define um número máximo de quadros por fala: observa novos quadros até confirmar por estabilidade/repetição ou pelo limite de 10 s.

**Onde o loop é limitado e onde não é:** o polling de tela é ilimitado de propósito enquanto a sessão estiver ativa. Captura tem limite local de 5 ou 3 tentativas por chamada, mas o serviço descarta/recria o capturador depois de uma falha e pode repetir essa recuperação sem limite externo. Portanto, uma falha persistente de captura pode manter o ciclo tentando até o usuário parar ou a fábrica não conseguir criar capturador. Uma fala tem até 3 tentativas do provedor; o Google pode usar 2 endpoints em cada tentativa. Uma fala futura pode iniciar outra sequência. Quatro é o teto de traduções simultâneas, não o limite de tentativas.

No exemplo abaixo, a primeira captura ocorre no primeiro ciclo (sem espera configurada). Depois de uma passagem OCR completa, o próximo ciclo espera 320 ms; a captura e o processamento do quadro anterior somam-se a esse sono. Por isso os valores da tabela de temporizadores são intervalos configurados, não promessa de tempo total de ponta a ponta.

### Exemplo A: uma fala completa

Configuração ilustrativa: OCR reconhece inglês, destino é português brasileiro, Google é o provedor escolhido, a autorização ainda é desconhecida, e o jogador permite o envio no prompt.

| Passo observado como se fosse um log ao vivo | Decisão de negócio/processo | O que acontece |
| --- | --- | --- |
| Captura #1 → OCR: falante `Aria`; fala `The ancient gate opens` | Há texto candidato e a confiança permite avaliá-lo; uma leitura só ainda pode estar incompleta. | A fala fica pendente para comparação com a próxima captura. |
| Captura #2 → OCR: falante `Aria`; fala `The ancient gate opens` | O texto útil se repete; o candidato é confirmado como diálogo estável. | O app prepara uma única tradução para essa fala. |
| Consentimento → Google: `Unknown` | O serviço consulta a decisão específica do provedor e apresenta a escolha ao jogador. | Neste exemplo, o jogador permite. Sem permissão, a solicitação de tradução não ocorre. |
| Envio ao Google → resposta: `O antigo portão se abre.` | O provedor traduz o texto reconhecido usando os idiomas escolhidos. | A fala original sai do dispositivo conforme a autorização concedida. |
| Atualização do overlay → `Aria` + tradução | O pipeline associa o rótulo do falante quando ele foi reconhecido. | O overlay exibe `Aria`, uma quebra de linha e `O antigo portão se abre.`; com TTS ativo, a tradução é falada uma vez. |

### Exemplo B: fala que cresce e depois muda para a próxima

Este exemplo mostra uma fala que aparece em partes, seguida por outro diálogo. O fluxo agrupa leituras progressivas da mesma fala e evita traduzir a mesma fala repetida em vários quadros.

| Quadro | OCR observado | Leitura do estado pelo app | Efeito visível esperado |
| --- | --- | --- | --- |
| #1 | `The guard welcomes every traveler to the old` | Nova candidata; ainda pode ser uma fala parcial. | Nenhuma tradução ainda. |
| #2 | `The guard welcomes every traveler to the old city` | A candidata se estendeu; o texto cresceu sem indicar uma fala diferente. | Nenhuma tradução ainda; o app continua observando. |
| #3 | `The guard welcomes every traveler to the old city` | A fala completa se repete e é confirmada. | Uma solicitação de tradução é iniciada para a fala completa. |
| #4 | `The guard welcomes every traveler to the old harbor` | Texto distinto; a fala anterior continua sendo a confirmada e o novo texto começa outra candidata. | O app não mistura `city` e `harbor`; começa a avaliar a próxima fala. |
| #5 | `The guard welcomes every traveler to the old harbor` | A nova candidata se repete e confirma a segunda fala. | Uma segunda tradução é iniciada. |

No teste, o ciclo depois do quadro #1 espera 320 ms porque houve uma checagem completa; a continuação parcial no quadro #2 classifica a próxima passagem como curta, então o quadro #3 vem após 115 ms configurados. A confirmação do quadro #3 também deixa o próximo ciclo curto, portanto #4 vem após 115 ms; o quadro #4 faz nova checagem completa, então #5 vem após 320 ms configurados. O tempo real entre quadros ainda inclui o tempo de captura, OCR e processamento da passagem anterior.

No teste correspondente, as entradas do tradutor ficam nesta ordem e uma vez cada: `The guard welcomes every traveler to the old city`, depois `The guard welcomes every traveler to the old harbor`. O TTS também recebe duas falas. A tradução simulada pelo teste usa o prefixo `Translated:`; num jogo real, o texto depende do provedor escolhido.

### Exemplo C: provedor indisponível

Para uma fala no Google, cada tentativa do provedor pode consultar o endpoint principal e, se ele falhar, o endpoint de reserva. Exemplo extremo, com todos os requests expirando no limite:

| Tempo acumulado nominal | Tentativa | Resultado |
| --- | --- | --- |
| 0 s a 40 s | 1: endpoint principal (20 s), endpoint reserva (20 s) | Sem resposta válida; espera 700 ms antes de tentar de novo. |
| 40,7 s a 80,7 s | 2: principal e reserva, até 20 s cada | Falha novamente; espera mais 700 ms. |
| 81,4 s a 121,4 s | 3: principal e reserva, até 20 s cada | A chamada da fala termina em erro; o serviço registra/exibe falha e volta ao monitoramento. |

Esse é um limite superior nominal por chamada para Google, não o tempo comum de resposta. DeepL/Yandex fazem até um request por tentativa, portanto o limite nominal é 3 x 20 s + 2 x 700 ms = 61,4 s. Uma fala futura pode iniciar uma nova chamada e outro conjunto de tentativas; não existe um teto de tentativas no total de uma sessão ativa.

### Quando o processo não publica uma fala

- **OCR sem texto válido:** a captura seguinte é analisada; não há chamada de tradução.
- **Candidato ainda incompleto:** o app acompanha continuações e leituras equivalentes. Se a fala parar de aparecer, o candidato pendente pode ser confirmado quando atingir o limite de espera de 10 segundos; a aplicação tenta então processá-lo.
- **Texto já tratado ou duplicado:** o cache e a comparação com a fala confirmada evitam novas traduções repetidas.
- **Consentimento desconhecido, negado ou cancelado:** o serviço não chama o provedor. A recusa fica registrada como `Denied` até o usuário alterá-la nas configurações; cancelar o prompt não grava uma decisão e uma tentativa futura pode perguntar novamente.
- **Falha de captura, OCR ou provedor:** o processamento comunica uma mensagem de erro pelo mediator/log conforme o tipo de falha; isso não equivale a uma tradução bem-sucedida no overlay.
- **TTS desligado:** a tradução ainda pode ser exibida; somente a leitura em voz alta é omitida.

As decisões de estabilidade, validade, cache, consentimento e publicação refletem o código atual e os testes de integração. O diagrama mostra o ciclo de negócio; a tabela detalha intervalos e limites por etapa. Nenhuma dessas esperas limita o polling total da sessão.

## Fronteiras e contratos

| Fronteira | Contrato atual | Observação para testes/manutenção |
| --- | --- | --- |
| Captura → processamento | `ICapturerFactory`, `IScreenCapturer` em `TraduSaga.Processing` | A implementação Windows fica no executável WPF. Os testes de processamento podem fornecer doubles da factory. |
| Processamento → OCR | `OcrEnginesFactory`, `IOCREngine`, `OcrTextLine` em `TraduSaga.OCR` | A interface não herda `IDisposable`; o lifetime de recursos internos dos engines merece revisão antes de mexer no cache. |
| OCR → texto candidato | `TextDetectionProvider`, filtros e candidatos em `TraduSaga.Processing` | Aqui estão normalização, separação de interlocutor e previsão usados para selecionar texto que altera o resultado exibido. |
| Processamento → tradução | `TranslatorFactory`, `ITranslator`, `TranslatorContext` | Provedores concretos implementam chamadas externas. A fábrica permite substituir tradutores nos testes de integração. |
| Processamento → consentimento | `IProviderConsentService` e `IProviderConsentPrompt` | O serviço aplica autorização por provedor antes da chamada de tradução. A apresentação do prompt é WPF. |
| Processamento → apresentação | `IChatTextMediator` / `ChatUITextMediator` | Adapta eventos de processamento à ViewModel e ao modelo do overlay. |
| Processamento → TTS | `TtsFactory`, `ITTSEngine` | Engine nulo e Windows são selecionados conforme configuração. |
| Configuração → persistência | `ConfigurationStorage` registra objetos de configuração e usa proteção/segredo do Infrastructure | Persistência é local; as chaves protegidas têm serviço dedicado. |

## Composition root e lifetimes do DI

O registro está em `App.ConfigureServices` (`src/TraduSaga/App.xaml.cs`) e o provider raiz é construído no construtor de `App`. Lifetimes observados:

| Lifetime | Registros | Uso observado / revisão |
| --- | --- | --- |
| Scoped | `SettingsViewModel`, `AppearanceSettingsViewModel`, `HotkeysSettingsViewModel`, `LanguagesSettingsViewModel`, `OcrSettingsViewModel` | `ChatWindowViewModel.OnShowHideSettings` cria um scope, resolve `SettingsViewModel` e descarta o scope no fechamento da janela por `DialogService.ShowWindowAsync`. Este caminho tem um limite de escopo explícito. |
| Singleton — configurações | `OcrGeneralConfiguration`, `TranslationConfiguration`, `TtsConfiguration`, `ChatWindowConfiguration`, `HotKeysConfiguration`, `SystemConfiguration`, `TextProcessingConfiguration`, `ScreenCaptureConfiguration`, `TranslationWindowGeometry` | Objetos compartilhados durante a sessão; `ISpeakerAreaConfiguration` aponta para a mesma instância de `ScreenCaptureConfiguration`. `ConfigurationStorage` registra e salva configurações no encerramento. |
| Singleton — UI/serviços | `IChatTextMediator`/`ChatUITextMediator`, `ChatWindowViewModel`, `ChatWindowModel`, `HotKeysServiceManager`, `DialogService`, `UpdateCheckService`, `LanguageService`, `TextDetectionProvider`, `TextValidityPredictor`, `IControllerService`/`GamepadService`, `IControllerInputProvider`/`ControllerInputProvider`, `ObservablePipe<Keystroke>`, `ICapturerFactory`/`ScreenCapturerFactory`, `IDataProtectionService`/`DpapiDataProtectionService`, `ISecretStore`/`DpapiSecretStore`, `IProviderConsentPrompt`/`WpfProviderConsentPrompt`, `IProviderConsentService`/`ProviderConsentService`, `ConfigurationStorage` | Há aliases de interface que retornam a mesma instância. UI, configuração e infraestrutura duradouras são partilhadas pelo provider raiz. |
| Transient | `IProcessingService`/`TranslationProcessingService`, `OcrEnginesFactory`, `TranslatorFactory`, `TextResultCacheService`, `IPredictor<InputTextPrediction, OutputTextPrediction>`/`MlPredictor<...>`, `LanguageDescriptorFactory`, `TtsFactory` | São criados quando resolvidos; `TranslationProcessingService` mantém estado de execução e implementa `IDisposable`, então sua duração efetiva depende do consumidor que o resolve. |

### Ownership e descarte observáveis

- `ChatWindowModel` é singleton e recebe `IProcessingService` transient no construtor. Portanto, a instância transiente é mantida pelo modelo pela duração efetiva do singleton, não por um scope curto.
- `TranslationProcessingService` cria e descarta o engine TTS ao trocar configuração; seu `Dispose()` descarta TTS, `TextDetectionProvider` e capturadores. Ele assina eventos das configurações no construtor. O método de descarte observado não remove essas assinaturas nem descarta explicitamente a lista `_engines`.
- `TextDetectionProvider` é registrado singleton e também implementa `IDisposable`; `TranslationProcessingService.Dispose()` chama `Dispose()` nele. A relação de ownership do `TextDetectionProvider` e seu `TextValidityPredictor` singleton deve ser definida antes de um encerramento/disposal do provider raiz, para evitar responsabilidades sobrepostas.
- O scope da janela de configurações é explicitamente descartado quando a janela fecha. O provider raiz (`App._serviceProvider`) não é descartado em `App.OnExit`; `OnExit` salva a configuração e encerra. As consequências de alterar essa ordem precisam ser verificadas junto dos serviços singleton descartáveis.
- `OcrEnginesFactory` mantém engines em cache, mas é transient e não implementa descarte. `IOCREngine` não declara `IDisposable`; versões concretas podem ter recursos nativos. Não se deve concluir que todos os engines vazam ou que são descartáveis sem inspecionar cada implementação.

Esses itens descrevem ownership no código visível, não provam falha em execução. Recomendações abaixo pedem testes de lifecycle antes de qualquer mudança.

## Dependências de plataforma, rede e código nativo

| Dependência | Local observado | Efeito na testabilidade/isolamento |
| --- | --- | --- |
| WPF e APIs Windows | Executável `TraduSaga`, UI/Dispatcher, Windows OCR (`Windows.Media.Ocr`) e instalação opcional de capacidades por PowerShell/UAC | Inicialização, janelas e prompt de consentimento dependem de ambiente Windows; regras puras e contratos devem continuar exercitáveis sem abrir UI. |
| API externa de tradução | `TraduSaga.Translation`: Google, DeepL e Yandex | Requer rede; testes devem usar tradutores substitutos/handlers sem transmitir texto real. |
| API de releases GitHub | `UpdateCheckService` no projeto principal | Requer rede para checagem de atualização; não participa do texto de diálogo. |
| OpenCV nativo | `TraduSaga.OCR`, `OpenCvSharp4.runtime.win`, `OpenCvSharpExtern.dll`, resolver e verificação de hash | Carregamento de DLL e integridade são inicializados no startup; manter testes do resolver isolados de downloads e com fixtures. |
| Captura/gráficos/entrada nativa | SharpDX/Direct3D/DXGI/XInput, P/Invoke `user32.dll`/`gdi32.dll` em serviços e utilitários Windows | Captura de tela, janelas e controle dependem de Windows e hardware/sessão; `ICapturerFactory` oferece uma fronteira para testes do processamento. |
| TTS Windows | `System.Speech` em `TraduSaga.TTS` | Engine usa voz instalada; a factory permite testar a escolha sem sintetizar fala real. |

A tabela resulta de referências de projeto, `PackageReference` e chamadas encontradas por busca estática no checkout. Ela não é auditoria de todas as dependências transitivas ou binários publicados.

## Plano incremental recomendado

As prioridades indicam ordem sugerida; cada item requer issue própria, implementação pequena e teste que cubra o comportamento do critério.

| Ordem | Refatoração proposta | Benefício | Risco/custo | Testes de regressão sugeridos |
| --- | --- | --- | --- | --- |
| 1 | Definir dono e término do `IProcessingService` da janela principal; fechar/desfazer subscriptions e recursos em ordem explícita. Avaliar também ownership de `TextDetectionProvider`, predictor e engines OCR. | Evita lifecycle implícito de recursos do processamento e torna shutdown previsível. | Médio: serviço segura recursos e eventos; mudanças incorretas podem interromper processamento ou descartar dependência compartilhada cedo. | Testes de integração para Start → Stop → Dispose, nenhum callback após descarte, e overlay preservando mensagens; teste de composição para resolução/descarte do grafo. |
| 2 | Separar o registro de serviços do corpo de `App.xaml.cs` em um ponto de composição ainda pertencente ao executável. | Reduz concentração no startup e permite testar resolução/lifetimes num container sem inicializar a janela. | Baixo a médio: registro duplicado ou divergente pode trocar lifetime e quebrar dependências. | Teste de composição que constrói provider e resolve serviços principais/settings scope; verificar aliases apontando à mesma instância. |
| 3 | Extrair a seleção/estabilização do diálogo do `TranslationProcessingService` em colaboradores somente quando os testes apontarem uma fronteira clara. | Mantém orquestração legível e amplia testes determinísticos do texto candidato. | Médio a alto: serviço tem concorrência, cancelamento, cache e chamadas paralelas; refatoração prematura pode mudar timing/texto exibido. | Reutilizar testes `StableDialoguePipelineTests`, `ProcessingFailureIntegrationTests` e testes unitários do candidato; adicionar casos de cancelamento/empate conforme regra escolhida. |
| 4 | Isolar adaptadores Windows/nativos do processamento onde ainda não existe contrato, sem duplicar `ICapturerFactory`, `IOCREngine`, `ITranslator` ou `ITTSEngine`. | Reduz dependência de APIs Windows em regras e permite doubles em testes. | Médio: abstrações muito amplas mascaram diferenças de recursos e erro nativo. | Testes de contrato por adapter e testes de regra usando doubles; manter testes de integridade do resolver OpenCV. |

O teste `StableDialoguePipelineTests` já percorre a lógica de diálogo integrada com doubles; `ProcessingFailureIntegrationTests` cobre falhas do processamento. `TraduSaga.UnitTests` cobre políticas e modelos isolados. A cobertura não comprova por si só lifecycle de DI, shutdown ou funcionamento de WPF em uma sessão Windows; esses pontos precisam de testes dedicados quando o código for alterado.

## Trade-offs e decisões registradas

- Reutilizar assemblies e contratos atuais mantém a direção de dependências existente e evita uma segunda abstração para captura, OCR, tradução ou fala.
- Documentar antes de extrair colaboradores reduz o risco de mover regras concorrentes sem um limite de teste claro; o custo é que o serviço de processamento permanece grande nesta entrega.
- Lifetimes e ownership são descritos como o container está configurado hoje. Nenhum lifetime foi alterado nesta entrega, pois a duração efetiva do serviço principal e o ownership do predictor/OCR precisam de testes de lifecycle.
- Não foi criado ADR de runtime: esta execução não escolheu um novo contrato ou framework. O mapa e os trade-offs acima formam a base para ADRs específicos quando uma refatoração futura exigir uma decisão arquitetural.

## Fora do escopo desta entrega

- Mudanças no runtime, refatoração de `TranslationProcessingService` e alteração de lifetimes.
- Reescrita ampla, migração do WPF/.NET, microserviços ou frameworks/camadas sem benefício demonstrado.
- Implementação da memória narrativa proposta no issue #38.
- Auditoria completa de dependências transitivas, binários publicados, serviços externos ou todos os caminhos de log.
