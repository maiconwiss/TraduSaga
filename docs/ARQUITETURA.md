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
