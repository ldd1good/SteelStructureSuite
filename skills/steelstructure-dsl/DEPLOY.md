# 部署到本机 Agent skills

把整个 steelstructure-dsl 目录复制（或 junction）到 Agent skills 目录（如 C:\Users\<you>\.agents\skills\steelstructure-dsl）。

- SKILL.md 为 AI 工作说明书；resources/ 为能力清单快照（随版本重新生成）
- 能力清单再生成：dotnet dist\DslCli\SteelStructureSuite.DslCli.dll catalog --out resources
- CLI 再发布：dotnet publish SteelStructureSuite.DslCli\SteelStructureSuite.DslCli.csproj -c Release -o dist\DslCli
- 两者必须在插件版本发布后同步刷新，保证 AI 看到的类型/参数边界与插件实际一致

