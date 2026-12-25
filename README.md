# ClassGenerator — DevToys extension

🇬🇧 English · [🇫🇷 Français](#français)

Paste a document (**JSON, CSV, XML, YAML, TOML**) or a contract (**JSON Schema, OpenAPI, AsyncAPI, Avro, XSD, GraphQL, SQL, WSDL, Protocol Buffers, Thrift, FlatBuffers**) and instantly get the matching classes, structs or interfaces in
**C#, Go, Java, Python, Rust or TypeScript**, with optional **parsing code**, for [DevToys 2](https://devtoys.app).
The extension is available in **English and French** (it follows the DevToys language).

```json
{ "id": 1, "name": "Ada", "email": null, "orders": [{ "total": 9.5, "paid": true }] }
```

```csharp
public class Root
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("email")]
    public JsonElement? Email { get; set; }

    [JsonPropertyName("orders")]
    public List<Order> Orders { get; set; } = new();
}
```

## Features

- **Sources**: JSON (comments and trailing commas tolerated), CSV with a header row (separator `,` `;` tab `|`,
  detected automatically), XML (attributes, text, repeated elements), YAML 1.2 (anchors, merge keys), TOML.
- **Contracts**: JSON Schema, OpenAPI 3 / Swagger 2, AsyncAPI 2 / 3 and Avro (`.avsc`), in JSON or YAML; XSD; WSDL; GraphQL schemas;
  Protocol Buffers (`.proto`), Avro IDL (`.avdl`), Thrift (`.thrift`), FlatBuffers (`.fbs`);
  SQL `CREATE TABLE` (PostgreSQL, MySQL, SQL Server, Oracle, SQLite), as JPA entities in Java. Types come from the contract:
  enumerations, dictionaries, dates, required fields, `$ref` (circular ones included).
- **Targets** and libraries used by the parsing code:

  | Language   | Generated types                 | JSON                | CSV                       | XML                          |
  |------------|---------------------------------|---------------------|---------------------------|------------------------------|
  | C#         | classes with attributes         | System.Text.Json    | CsvHelper                 | XmlSerializer                |
  | Go         | structs with tags               | encoding/json       | encoding/csv              | encoding/xml                 |
  | Java 16+   | records (Jackson annotations)   | jackson-databind    | jackson-dataformat-csv    | jackson-dataformat-xml       |
  | Python 3.9+| dataclasses                     | json                | csv                       | xml.etree.ElementTree        |
  | Rust       | structs deriving serde          | serde_json          | csv                       | quick-xml                    |
  | TypeScript | interfaces                      | JSON.parse          | built-in RFC 4180 parser  | DOMParser                    |

  | Language   | YAML                    | TOML                    |
  |------------|-------------------------|-------------------------|
  | C#         | YamlDotNet              | Tomlyn                  |
  | Go         | yaml.v3                 | go-toml v2              |
  | Java 16+   | jackson-dataformat-yaml | jackson-dataformat-toml |
  | Python     | PyYAML                  | tomllib (3.11+)         |
  | Rust       | serde_yaml_ng           | toml                    |
  | TypeScript | yaml                    | smol-toml               |

- **Type inference over every sample**: `int` / `long` / `double` / `bool` / `string`, nested classes,
  lists, optional fields (key missing or `null` in one sample), values like `007` kept as text.
- **Naming**: identifiers follow each language's conventions (`first name` → `FirstName`, `first_name`, `firstName`),
  keywords are escaped, list item classes are singularized (`orders` → `Order`).
- **Smart detection**: copy JSON, XML or a CSV table, DevToys suggests the tool and prefills it.
- **Command line**: see below.

## Command line

```bash
devtoys.cli classgen --file users.json --language python --parser
cat orders.csv | devtoys.cli cg -l go -o orders.go -i
devtoys.cli cg --input "{\"id\": 1}" -l ts --root User
```

| Option              | Description                                                                  |
|---------------------|------------------------------------------------------------------------------|
| `--input`, `-i`     | Source document as text. Put `-i` last to read a pipe (`cat x.json \| … -i`). |
| `--file`, `-f`      | Source file.                                                                 |
| `--language`, `-l`  | `csharp`, `go`, `java`, `python`, `rust`, `typescript` (or `cs`, `py`, `rs`, `ts`). |
| `--format`          | `auto` (default), `json`, `csv`, `xml`, `yaml`, `toml`, `jsonschema`, `openapi`, `asyncapi`, `avro`, `xsd`, `graphql`, `sql`, `wsdl`, `protobuf`, `avroidl`, `thrift`, `flatbuffers`. |
| `--delimiter`, `-d` | `auto` (default), `comma`, `semicolon`, `tab`, `pipe` or the character.      |
| `--root`, `-r`      | Root class name.                                                             |
| `--parser`, `-p`    | Also generate the parsing code.                                              |
| `--output`, `-o`    | Write the code to a file instead of the standard output.                     |

Exit codes: `0` success, `1` invalid option or document, `2` unexpected error.

## Known limitations

- XML namespaces are ignored (only local names are kept).
- C# / XmlSerializer cannot make attributes nullable: a missing attribute gets its default value.
- Structurally identical objects under different keys produce distinct classes.
- YAML: one document at a time. Java: Jackson does not resolve aliases nor merge keys (`<<`).
  TypeScript: the `yaml` library reads `007` as the number 7, although the field is typed as text.
- Contracts: data classes only, no client nor server code. `$ref` to other files are refused, `allOf` is flattened,
  and a choice between different types (`oneOf`, `anyOf`, Avro unions) becomes `object`, `any`, `JsonNode`…
- Contracts: `--parser` only applies to a JSON Schema describing an object or a list of objects, and to an XSD with a single root element
  (Python also gets `from_dict` for OpenAPI, AsyncAPI and GraphQL, and `from_element` for WSDL); `--root` is only used for JSON Schema, XSD and Avro.
- XSD: one file (no `import` nor `include`); inheritance is flattened; `xs:list` and `xs:union` are text; `xs:any` and `xml:*` attributes are left out.
- GraphQL: operations (`Query`, `Mutation`, `Subscription`) and arguments are left out; unions and unknown scalars are untyped.
- WSDL: requests and responses only, without the SOAP envelope.
- Protocol Buffers, Avro IDL, Thrift, FlatBuffers: data classes without binary serialization; services are left out; types of imported files
  are refused, except the ones of `google.protobuf`. Protocol Buffers fields take their JSON name (`user_id` is `userId`).
- SQL: foreign keys stay plain columns; C# enumerations stay `string`; a Java one too when its values are not valid constant names.
- C#: the generated enumerations need .NET 9 or the System.Text.Json 9 package.
- TOML dates have no type of their own: they become `object`, `any`, `JsonNode`…
- JSON, XML and CSV are suggested from the clipboard; YAML and TOML are not. A contract in JSON is suggested as JSON.

## Installation

Download the `.nupkg` from the GitHub releases (or the build artifacts), then in DevToys:
**Manage extensions** → **Install an extension** → choose the file → restart DevToys.

## Development

Every folder has a `README.md` describing its role and files: start with [src/ClassGenerator.DevToys](src/ClassGenerator.DevToys/README.md).

```bash
dotnet build ClassGenerator.DevToys.sln
dotnet test ClassGenerator.DevToys.sln
dotnet pack src/ClassGenerator.DevToys/ClassGenerator.DevToys.csproj -c Release -o artifacts
```

To debug, set the `DevToysGuiDebugEntryPoint` (and `DevToysCliDebugEntryPoint`) environment variables to the
DevToys executables, then use the **DevToys GUI** / **DevToys CLI** profiles (Visual Studio) or the
**Lancer DevToys Debug** configurations (VS Code).

To refresh the wiki screenshots, clone the wiki next to this repository (`../ClassGenerator.wiki`), then run
`.\generate-docs.ps1` (Windows). It closes DevToys, and restores its settings afterwards.
The capture tool has its own solution, `tools/ClassGenerator.Docs.sln`: the main solution and the CI do not build it.

```text
src/ClassGenerator.DevToys/
├── Core/            business logic: readers, contracts, schema inference, one generator per language
├── Data/            file access (IFileStorageService) used by the CLI
├── Models/          requests, results, schema and document tree
├── Resources/       Strings.resx (English) and Strings.fr.resx (French)
├── SmartDetection/  CSV clipboard detector
├── UI/              GUI tool and CLI command
└── Utils/           constants, exception, logging

tools/ClassGenerator.DocsCapture/   wiki screenshots (Playwright)
```

---

## Français

Collez un document (**JSON, CSV, XML, YAML, TOML**) ou un contrat (**JSON Schema, OpenAPI, AsyncAPI, Avro, XSD, GraphQL, SQL, WSDL, Protocol Buffers, Thrift, FlatBuffers**) et obtenez instantanément les classes, structures ou interfaces correspondantes
en **C#, Go, Java, Python, Rust ou TypeScript**, avec en option le **code de parsing**, pour [DevToys 2](https://devtoys.app).
L'extension est disponible en **anglais et en français** (elle suit la langue de DevToys).

### Fonctionnalités

- **Sources** : JSON (commentaires et virgules finales tolérés), CSV avec ligne d'en-tête (séparateur `,` `;` tabulation `|`
  détecté automatiquement), XML (attributs, texte, éléments répétés), YAML 1.2 (ancres, clés de fusion), TOML.
- **Contrats** : JSON Schema, OpenAPI 3 / Swagger 2, AsyncAPI 2 / 3 et Avro (`.avsc`), en JSON ou YAML ; XSD ; WSDL ; schémas GraphQL ;
  Protocol Buffers (`.proto`), Avro IDL (`.avdl`), Thrift (`.thrift`), FlatBuffers (`.fbs`) ;
  SQL `CREATE TABLE` (PostgreSQL, MySQL, SQL Server, Oracle, SQLite), en entités JPA pour Java. Les types viennent du contrat :
  énumérations, dictionnaires, dates, champs obligatoires, `$ref` (y compris circulaires).
- **Cibles** : C#, Go, Java 16+, Python 3.9+, Rust, TypeScript, avec les bibliothèques indiquées dans les tableaux ci-dessus.
- **Inférence de types sur tous les échantillons** : entiers 32/64 bits, décimaux, booléens, chaînes, classes imbriquées,
  listes, champs optionnels (clé absente ou `null`), valeurs comme `007` conservées en texte.
- **Nommage** selon les conventions de chaque langage, mots-clés échappés, classes d'éléments de liste au singulier.
- **Détection intelligente** : copiez du JSON, du XML ou un tableau CSV, DevToys propose l'outil et le pré-remplit.
- **Ligne de commande** : `devtoys.cli classgen` (alias `cg`), mêmes options que ci-dessus.

### Limites connues

- Les espaces de noms XML sont ignorés (seuls les noms locaux sont conservés).
- En C#, XmlSerializer ne gère pas les attributs nullables : un attribut absent prend sa valeur par défaut.
- Des objets de même structure sous des clés différentes donnent des classes distinctes.
- YAML : un seul document à la fois. En Java, Jackson ne résout ni les alias ni les clés de fusion (`<<`).
  En TypeScript, la bibliothèque `yaml` lit `007` comme le nombre 7, alors que le champ est typé en texte.
- Contrats : classes de données seulement, sans code client ni serveur. Les `$ref` vers d'autres fichiers sont refusés, `allOf` est aplati,
  et un choix entre types différents (`oneOf`, `anyOf`, unions Avro) devient `object`, `any`, `JsonNode`…
- Contrats : `--parser` ne s'applique qu'à un JSON Schema décrivant un objet ou une liste d'objets, et à un XSD avec un seul élément racine
  (Python reçoit aussi `from_dict` pour OpenAPI, AsyncAPI et GraphQL, et `from_element` pour WSDL) ; `--root` ne sert que pour JSON Schema, XSD et Avro.
- XSD : un seul fichier (ni `import` ni `include`) ; l'héritage est aplati ; `xs:list` et `xs:union` sont du texte ; `xs:any` et les attributs `xml:*` sont omis.
- GraphQL : les opérations (`Query`, `Mutation`, `Subscription`) et les arguments sont omis ; les unions et les scalaires inconnus ne sont pas typés.
- WSDL : requêtes et réponses seulement, sans l'enveloppe SOAP.
- Protocol Buffers, Avro IDL, Thrift, FlatBuffers : classes de données sans sérialisation binaire ; les services sont omis ; les types de fichiers importés
  sont refusés, sauf ceux de `google.protobuf`. Les champs Protocol Buffers prennent leur nom JSON (`user_id` devient `userId`).
- SQL : les clés étrangères restent de simples colonnes ; les énumérations restent des `string` en C#, et en Java si leurs valeurs ne sont pas des noms de constantes valides.
- C# : les énumérations générées demandent .NET 9 ou le paquet System.Text.Json 9.
- Les dates TOML n'ont pas de type dédié : elles deviennent `object`, `any`, `JsonNode`…
- Le presse-papiers fait proposer l'outil pour JSON, XML et CSV, pas pour YAML ni TOML.

### Installer l'extension

Téléchargez le `.nupkg` (releases GitHub ou artefacts du CI), puis dans DevToys :
**Gérer les extensions** → **Installer une extension** → choisissez le fichier → redémarrez DevToys.
