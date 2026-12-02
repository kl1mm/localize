# Version Changes

### From version 3.0

#### BREAKING - Requires the .NET 10 SDK
The generator is now built against Roslyn 5.0 (`Microsoft.CodeAnalysis.CSharp` 5.0.0), which ships with the
.NET 10 SDK. Older compilers (e.g. the .NET 8/9 SDK) no longer load the generator; use version 2.x there.
The generated code still works for all target frameworks.

#### BREAKING - `GetAll` returns a read-only dictionary
`GetAll(cultureInfo)` now returns `IReadOnlyDictionary<string, string>`. Before, it returned the internal
dictionary, so callers could modify (e.g. `Clear()`) the translations of the whole process.

#### Fixed
- Works with `InvariantGlobalization`: translations are looked up by culture name; the generated code no longer
  creates `CultureInfo` instances, which threw a `TypeInitializationException` in invariant mode.
- Equally named files in different folders (e.g. `Feature1/Texts_de.json`, `Feature2/Texts_de.json`) generate
  separate classes instead of crashing the generator.
- Folder and file names that are no valid C# identifiers (`my-texts/`, `2024/`, `my-locale_de.json`) are converted
  (`my_texts`, `_2024`, `my_locale`) instead of generating code that does not compile.
- Values are escaped correctly (e.g. ` `, control characters); doc comments are XML-safe.
- Cultures whose name is a C# keyword (`is` - Icelandic, `as` - Assamese) compile.
- The generator no longer crashes but reports a diagnostic:
  - `SGL0005` (error): file name without culture suffix (e.g. `Texts.json`)
  - `SGL0006` (error): no file for the `NeutralCulture`
  - `SGL0007` (warning): duplicate json key - the last value is used
  - `SGL0008` (warning): json key collides with a generated member (`GetString`, `GetAll`, the class name, …) -
    no property is generated, the value is available via `GetString`

#### Maintenance
- The generator references `Microsoft.CodeAnalysis.CSharp` instead of `Microsoft.CodeAnalysis.CSharp.Workspaces`
- Tests run on .NET 11 with xunit v3 (Microsoft.Testing.Platform)
- Central package management (`Directory.Packages.props`) and shared `Directory.Build.props`

### From version 2.0

#### Added `GetString` on nested sections
`GetString(key, cultureInfo)` is now also generated on nested section classes and
resolves the section-prefixed key, so lookups work at every hierarchy level:

```csharp
MyLocale.Sub.GetString("SubText");
MyLocale.Sub.DoublyNested.GetString("Something");
MyLocale.Sub.GetString("DoublyNested::Something");
```

#### BREAKING - New `Localize` element

The json files are no longer specified via `AdditionalFiles` but rather via `Localize` element.
```xml
<Project Sdk="Microsoft.NET.Sdk">
    <ItemGroup>
        <PackageReference Include="kli.Localize" Version="2.0.*" />

        <Localize Include="Localizations\Locale_*.json" 
                         NamespaceName="Namespace.Of.Your.Choice"
                         ClassName="MyClassName"
                         NeutralCulture="de" />
    </ItemGroup>
</Project>
```

#### Added new diagnostic
- SGL0004 : Localize element is missing NeutralCulture attribute for files: "\<Localize file that is missing the attribute\>".

**Neutral culture** is no longer assumed but needs to be specified via the `NeutralCulture` attribute.
This also means from now on, every file needs a culture postfix.
So the "neutral culture" file has to be postfixed accordingly (`_<your_neutralculture>.json`).


### From version 1.0

#### BREAKING - Ignore none JSON-String/Object values
All properties that are not string or object will be ignored. 
```json
{
    "Number": 4.2,
    "Bool": true,
    "Null": null,
    "Array": [1,2,3]
}
```

#### [Add Support for Nested Classes #8](https://github.com/kl1mm/localize/issues/8)
It is now possible to use JSON objects in the localization files.
During generation, the structure is mapped as a nested class for access

```json
{
    "SomeText": "some text",
    "Sub": 
    {
        "FileNotFound": "Not found",
        "DivideByZero": "x / zero"
    },
    "UI":{
        "LabelOne": "One",
        "LabelTwo": "Two",
        "Login": {
            "LabelUserName": "User",
            "LabelPassword": "Pass"
        }
    }
}
```
#### Improved Diagnostics
 - SGL0001: InvalidJsonFileFormat - `<JsonReaderException.Message>`
 - SGL0002: InvalidJsonPropertyName - `Json property key must be a valid C# identifier`
 - SGL0003: InvalidJsonTokenType - `Json property value must be an object or a string`

All diagnostics came with LinePostion (linenumber & column)

### From version 0.8

It is now possible to override the namespace and the class/file name that will be generated:
```xml
<Project Sdk="Microsoft.NET.Sdk">
    <ItemGroup>
        <PackageReference Include="kli.Localize" Version="0.8.*" />

        <AdditionalFiles Include="Localizations\Locale.json" 
                         NamespaceName="Namespace.Of.Your.Choice"
                         ClassName="MyClassName" />
    </ItemGroup>
</Project>
```
From which the following is generated:
```csharp
namespace Namespace.Of.Your.Choice
{
    ...
    public sealed class MyClassName {
    ...
```
