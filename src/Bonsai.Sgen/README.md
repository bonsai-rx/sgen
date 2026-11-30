## About

`Bonsai.Sgen` is a code generator tool for the [Bonsai visual reactive programming language](https://bonsai-rx.org). It uses [JSON Schema](https://json-schema.org/) to specify [record data types](https://en.wikipedia.org/wiki/Record_(computer_science)), and generates operators to create and manipulate these records. It builds on [NJsonSchema](https://github.com/RicoSuter/NJsonSchema), adding further customization of the generated code and features specific to Bonsai.

## How to Use

1. Install `Bonsai.Sgen` as a local tool:

    ```cmd
    dotnet new tool-manifest
    ```

    ```cmd
    dotnet tool install --local Bonsai.Sgen
    ```

2. Generate YAML or JSON serialization classes from a schema file into the `Extensions` folder of the project:

    ```cmd
    dotnet bonsai.sgen schema.json -o Extensions --serializer yaml
    ```

    ```cmd
    dotnet bonsai.sgen schema.json -o Extensions --serializer json
    ```

3. Install the runtime package for the chosen serializer, `Bonsai.Sgen.Runtime.Yaml` or `Bonsai.Sgen.Runtime.Json`, from the Bonsai package manager.

4. Add a reference to the same package to the `Extensions.csproj` file, with the same version as `Bonsai.Sgen`:

    ```xml
    <PackageReference Include="Bonsai.Sgen.Runtime.Yaml" Version="0.12.0" />
    ```

    ```xml
    <PackageReference Include="Bonsai.Sgen.Runtime.Json" Version="0.12.0" />
    ```

Schemas can also be exported from Python models through the [bonsai-sgen](https://pypi.org/project/bonsai-sgen/) package, which provides Pydantic base classes following the conventions of `Bonsai.Sgen`.

## Additional Documentation

For additional documentation and examples, refer to the [official Bonsai.Sgen documentation](https://bonsai-rx.org/sgen).

## Feedback & Contributing

`Bonsai.Sgen` is released as open source under the [MIT license](https://licenses.nuget.org/MIT). Bug reports and contributions are welcome at [the GitHub repository](https://github.com/bonsai-rx/sgen).
