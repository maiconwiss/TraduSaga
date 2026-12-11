# Cobertura dos testes unitários

A suíte geral fica em `tests/TraduSaga.UnitTests`; os testes de segurança continuam em `tests/TraduSaga.Security.Tests`. A CI Windows executa as duas suítes e anexa `coverage.cobertura.xml` ao run como artefato `unit-test-coverage-<run_id>`. O artefato contém métricas de cobertura de código, não dados de execução do usuário.

## Baseline inicial

Medido em **2026-12-11** com 58 testes da suíte `TraduSaga.UnitTests`, Coverlet `10.1.1`, `Microsoft.NET.Test.Sdk` `18.12.0` e configuração Release. A medição usou o worktree da branch `feature/issue-42`, baseada no commit `7869d124b44488bd81503b1e3a755f39db85918b`; as alterações desta issue ainda não estavam commitadas durante a medição.

| Assembly | Linhas cobertas | Ramos cobertos |
| --- | ---: | ---: |
| Total dos assemblies selecionados | 13,69% | 15,54% |
| `TraduSaga` | 5,27% | 9,41% |
| `TraduSaga.Infrastructure` | 56,99% | 22,85% |
| `TraduSaga.OCR` | 2,42% | 0,00% |
| `TraduSaga.Processing` | 35,83% | 33,86% |
| `TraduSaga.Translation` | 30,18% | 16,40% |
| `TraduSaga.Utils` | 11,72% | 26,71% |

O relatório seleciona esses assemblies em `coverlet.runsettings`. O baixo total reflete código de produção ainda fora dos casos exercitados, sobretudo no assembly do aplicativo; serve como referência para priorizar cobertura por módulo. A suíte não cobre o assembly `TraduSaga.TTS`. Não há limite percentual global: metas incrementais devem acompanhar novos testes úteis para cada módulo.

## Reproduzir localmente

Execute em Windows com o SDK .NET 8 instalado e os pacotes restaurados no modo bloqueado:

```powershell
dotnet restore TraduSaga.sln --locked-mode
dotnet test tests\TraduSaga.UnitTests\TraduSaga.UnitTests.csproj --configuration Release --no-restore -p:SkipPredictionModelCopy=true -p:DebugSymbols=true -p:DebugType=portable --collect:"XPlat Code Coverage" --settings tests\TraduSaga.UnitTests\coverlet.runsettings --results-directory artifacts\coverage
```

A opção de símbolos portáveis é necessária porque `Directory.Build.props` desativa símbolos por padrão. O XML Cobertura fica em `artifacts/coverage/<guid>/coverage.cobertura.xml`. A execução da CI faz o mesmo teste e publica esse XML como artefato do run.
