"""Tests for the command line that exports schemas and generates code."""

import json
import os
import shlex
import shutil
import subprocess
import sys
import types
import warnings
from importlib.metadata import version
from pathlib import Path
from typing import Any

import pytest
from models import derived

from bonsai.sgen import SgenWarning, cli, schema_types, write_schema

requires_dotnet = pytest.mark.skipif(
    shutil.which("dotnet") is None, reason="The .NET SDK is not installed."
)
"""Marks a test that runs the local generator."""


def _command_line(command: list[str]) -> str:
    return subprocess.list2cmdline(command) if os.name == "nt" else shlex.join(command)


def _fake_generator(directory: Path, reported_version: str) -> list[str]:
    script = directory / "fake generator.py"
    script.write_text(
        "import sys\n"
        f"print({reported_version!r}) if '--version' in sys.argv else sys.stdin.read()\n"
    )
    return [sys.executable, str(script)]


def _write_settings(folder: Path, settings: str) -> None:
    (folder / "pyproject.toml").write_text(f"[tool.bonsai-sgen]\n{settings}")


_CHECK_SETTINGS = 'modules = ["models.base"]\noutput = "src/{namespace}"\nschemas = "schemas"\n'
"""Settings generating one namespace with its schema, as checked by the check mode tests."""

_CHECK_CODE = Path("src", "TestHelper.Base", "TestHelper.Base.Generated.cs")
"""Code generated from the check mode settings, relative to their folder."""


def _generate_for_check(tmp_path: Path, monkeypatch: pytest.MonkeyPatch, generator: list[str]):
    monkeypatch.setenv("BONSAI_SGEN", _command_line(generator))
    _write_settings(tmp_path, _CHECK_SETTINGS)
    monkeypatch.chdir(tmp_path)
    assert cli.main(["generate"]) == 0


def test_module_entry_point_runs():
    """The package runs as a module with python -m."""
    command = [sys.executable, "-m", "bonsai.sgen", "export", "--help"]
    result = subprocess.run(command, capture_output=True, text=True, check=True)
    assert "--allow-local-types" in result.stdout


def test_console_script_imports_from_current_folder(tmp_path: Path):
    """The console script imports modules from the current folder."""
    script = shutil.which("bonsai-sgen", path=str(Path(sys.executable).parent))
    assert script is not None
    command = [script, "export", "models.base", "-o", str(tmp_path)]
    subprocess.run(command, cwd=Path(__file__).parent, check=True)
    assert (tmp_path / "TestHelper.Base.json").exists()


def test_main_restores_module_search_path(tmp_path: Path, monkeypatch: pytest.MonkeyPatch):
    """Running the command in-process leaves the module search path as it was."""
    monkeypatch.chdir(tmp_path)
    search_path = list(sys.path)
    assert cli.main(["export", "models.base", "-o", str(tmp_path)]) == 0
    assert sys.path == search_path


def test_export_writes_schema_per_namespace(tmp_path: Path):
    """Each namespace is written to a file named after it, as write_schema writes it."""
    output = tmp_path / "schemas"
    assert cli.main(["export", "models.derived", "models.base", "-o", str(output)]) == 0
    expected = write_schema(tmp_path, *schema_types(derived))
    assert (output / expected.name).read_bytes() == expected.read_bytes()
    assert sorted(path.name for path in output.iterdir()) == [
        "TestHelper.Base.json",
        "TestHelper.Derived.json",
    ]


def test_export_writes_namespace_folders(tmp_path: Path):
    """A namespace placeholder in the output location writes each namespace to its own folder."""
    output = str(tmp_path / "{namespace}" / "Schemas")
    assert cli.main(["export", "models.derived", "models.base", "-o", output]) == 0
    assert sorted(path.relative_to(tmp_path).as_posix() for path in tmp_path.rglob("*.json")) == [
        "TestHelper.Base/Schemas/TestHelper.Base.json",
        "TestHelper.Derived/Schemas/TestHelper.Derived.json",
    ]


def test_export_modules_sharing_namespace_write_one_file(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
):
    """Modules declaring the same namespace are exported together to a single file."""
    sources = {
        "home_dogs": "class Dog(SchemaModel):\n    name: str\n",
        "home_cats": "class Cat(SchemaModel):\n    lives: int = 9\n",
    }
    for name, source in sources.items():
        module = types.ModuleType(name)
        module.SGEN_NAMESPACE = "TestHelper.Home"  # pyright: ignore[reportAttributeAccessIssue]
        monkeypatch.setitem(sys.modules, name, module)
        exec("from bonsai.sgen import SchemaModel\n" + source, module.__dict__)

    assert cli.main(["export", *sources, "-o", str(tmp_path)]) == 0
    assert [path.name for path in tmp_path.iterdir()] == ["TestHelper.Home.json"]
    definitions = json.loads((tmp_path / "TestHelper.Home.json").read_text())["$defs"]
    assert set(definitions) == {"Dog", "Cat"}


def test_export_package_includes_submodules(tmp_path: Path, monkeypatch: pytest.MonkeyPatch):
    """A package exports every submodule with schema types, including namespace packages."""
    header = "from bonsai.sgen import SchemaModel\n"
    files = {
        "home/__init__.py": "",
        "home/__main__.py": "raise RuntimeError('The entry point was imported.')\n",
        "home/helpers.py": "CAPACITY = 2\n",
        "home/dogs.py": f"{header}SGEN_NAMESPACE = 'TestHelper.Home'\n"
        "class Dog(SchemaModel):\n    name: str\n",
        "home/cats.py": f"{header}SGEN_NAMESPACE = 'TestHelper.Home'\n"
        "class Cat(SchemaModel):\n    lives: int = 9\n",
        "home/aviary/birds.py": f"{header}SGEN_NAMESPACE = 'TestHelper.Aviary'\n"
        "class Bird(SchemaModel):\n    wings: int = 2\n",
    }
    for name, source in files.items():
        path = tmp_path / "src" / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(source)
    monkeypatch.syspath_prepend(str(tmp_path / "src"))

    output = tmp_path / "schemas"
    assert cli.main(["export", "home", "-o", str(output)]) == 0
    assert sorted(path.name for path in output.iterdir()) == [
        "TestHelper.Aviary.json",
        "TestHelper.Home.json",
    ]
    definitions = json.loads((output / "TestHelper.Home.json").read_text())["$defs"]
    assert set(definitions) == {"Dog", "Cat"}


def test_export_package_without_schema_types_raises(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
):
    """A package whose submodules define no schema types raises an error."""
    package = tmp_path / "src" / "empty_home"
    package.mkdir(parents=True)
    (package / "helpers.py").write_text("CAPACITY = 2\n")
    monkeypatch.syspath_prepend(str(tmp_path / "src"))
    assert cli.main(["export", "empty_home", "-o", str(tmp_path / "schemas")]) == 1
    assert "Package empty_home defines no schema types" in capsys.readouterr().err


def test_export_warning_shown_as_message(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
):
    """A warning is shown as a message of the command, without the source that raised it."""
    export = cli.export_schema

    def export_with_warning(*args: Any, **kwargs: Any) -> Any:
        warnings.warn("Household.animal needs attention", SgenWarning, stacklevel=2)
        return export(*args, **kwargs)

    monkeypatch.setattr(cli, "export_schema", export_with_warning)
    assert cli.main(["export", "models.owners", "-o", str(tmp_path)]) == 0
    message = capsys.readouterr().err
    assert "bonsai-sgen: warning: Household.animal needs attention" in message
    assert ".py:" not in message


def test_export_local_types_raise_without_option(
    tmp_path: Path, capsys: pytest.CaptureFixture[str]
):
    """Local types raise an error unless allowed, and no schema file is written."""
    output = tmp_path / "schemas"
    assert cli.main(["export", "models.plain", "-o", str(output)]) == 1
    assert "Missing type names" in capsys.readouterr().err
    assert not output.exists()


def test_export_allows_local_types(tmp_path: Path):
    """Local types are exported when the option allows them."""
    assert cli.main(["export", "models.plain", "--allow-local-types", "-o", str(tmp_path)]) == 0
    definitions = json.loads((tmp_path / "TestHelper.Plain.json").read_text())["$defs"]
    assert "x-sgen-typename" not in definitions["Basket"]


def test_export_allows_local_types_from_settings(tmp_path: Path, monkeypatch: pytest.MonkeyPatch):
    """Local types are exported when the settings allow them."""
    _write_settings(tmp_path, 'modules = ["models.plain"]\nallow-local-types = true\n')
    monkeypatch.chdir(tmp_path)
    assert cli.main(["export"]) == 0
    assert (tmp_path / "TestHelper.Plain.json").exists()


def test_export_module_without_namespace_raises(tmp_path: Path, capsys: pytest.CaptureFixture[str]):
    """A module that declares no namespace raises an error."""
    assert cli.main(["export", "models.unnamed", "-o", str(tmp_path)]) == 1
    assert "does not declare SGEN_NAMESPACE" in capsys.readouterr().err


def test_export_missing_module_raises(tmp_path: Path, capsys: pytest.CaptureFixture[str]):
    """A module that cannot be imported raises an error."""
    assert cli.main(["export", "models.missing", "-o", str(tmp_path)]) == 1
    assert "No module named 'models.missing'" in capsys.readouterr().err


def test_export_reads_settings_from_parent_folder(tmp_path: Path, monkeypatch: pytest.MonkeyPatch):
    """The nearest pyproject.toml with settings is used, with paths relative to its folder."""
    _write_settings(tmp_path, 'modules = ["models.base"]\nschemas = "schemas"\n')
    (tmp_path / "src").mkdir()
    (tmp_path / "src" / "pyproject.toml").write_text('[project]\nname = "src"\n')
    monkeypatch.chdir(tmp_path / "src")
    assert cli.main(["export"]) == 0
    assert (tmp_path / "schemas" / "TestHelper.Base.json").exists()


def test_arguments_override_settings(tmp_path: Path, monkeypatch: pytest.MonkeyPatch):
    """Each argument on the command line overrides its own setting and keeps the others."""
    _write_settings(tmp_path, 'modules = ["models.base"]\noutput = "out"\n')
    monkeypatch.chdir(tmp_path)
    assert cli.main(["export", "models.derived"]) == 0
    assert cli.main(["export", "-o", "other"]) == 0
    assert sorted(path.relative_to(tmp_path).as_posix() for path in tmp_path.rglob("*.json")) == [
        "other/TestHelper.Base.json",
        "out/TestHelper.Derived.json",
    ]


def test_export_schemas_location_takes_precedence_over_output(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
):
    """Export uses the schemas setting over the output setting, and its argument over both."""
    _write_settings(tmp_path, 'modules = ["models.base"]\noutput = "out"\nschemas = "schemas"\n')
    monkeypatch.chdir(tmp_path)
    assert cli.main(["export"]) == 0
    assert cli.main(["export", "models.derived", "-o", "other"]) == 0
    assert sorted(path.relative_to(tmp_path).as_posix() for path in tmp_path.rglob("*.json")) == [
        "other/TestHelper.Derived.json",
        "schemas/TestHelper.Base.json",
    ]


def test_unknown_setting_raises(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
):
    """An unknown setting raises an error."""
    _write_settings(tmp_path, 'module = ["models.base"]\n')
    monkeypatch.chdir(tmp_path)
    assert cli.main(["export"]) == 1
    assert "Unknown setting module" in capsys.readouterr().err


def test_setting_of_wrong_type_raises(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
):
    """A setting of the wrong type raises an error."""
    _write_settings(tmp_path, 'modules = "models.base"\n')
    monkeypatch.chdir(tmp_path)
    assert cli.main(["export"]) == 1
    assert "Setting modules" in capsys.readouterr().err


def test_unknown_serializer_setting_raises(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
):
    """An unsupported serializer raises an error."""
    _write_settings(tmp_path, 'modules = ["models.base"]\nserializer = ["xml"]\n')
    monkeypatch.chdir(tmp_path)
    assert cli.main(["generate"]) == 1
    assert "Unknown serializer xml" in capsys.readouterr().err


def test_export_without_modules_raises(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
):
    """A command with no modules on the command line or in the settings raises an error."""
    monkeypatch.chdir(tmp_path)
    with pytest.raises(SystemExit) as raised:
        cli.main(["export"])
    assert raised.value.code == 2
    message = capsys.readouterr().err
    assert message.startswith("usage: bonsai-sgen export")
    assert "error: no modules specified" in message


def test_generate_version_mismatch_raises(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
):
    """A generator from another minor release raises an error."""
    monkeypatch.delenv("BONSAI_SGEN", raising=False)
    monkeypatch.setattr(cli, "_DEFAULT_COMMAND", tuple(_fake_generator(tmp_path, "99.0.0")))
    assert cli.main(["generate", "models.derived", "-o", str(tmp_path)]) == 1
    message = capsys.readouterr().err
    assert "Bonsai.Sgen 99.0.0 does not match" in message
    assert version("bonsai-sgen") in message


def test_generate_matching_minor_release_runs(tmp_path: Path, monkeypatch: pytest.MonkeyPatch):
    """A generator from the same minor release runs, whatever its patch version."""
    monkeypatch.delenv("BONSAI_SGEN", raising=False)
    major, minor = version("bonsai-sgen").split(".")[:2]
    command = _fake_generator(tmp_path, f"{major}.{minor}.7")
    monkeypatch.setattr(cli, "_DEFAULT_COMMAND", tuple(command))
    assert cli.main(["generate", "models.derived", "-o", str(tmp_path)]) == 0


def test_generate_missing_generator_raises(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
):
    """A generator that does not run raises an error."""
    monkeypatch.delenv("BONSAI_SGEN", raising=False)
    monkeypatch.setattr(cli, "_DEFAULT_COMMAND", (sys.executable, "-c", "raise SystemExit(1)"))
    assert cli.main(["generate", "models.derived", "-o", str(tmp_path)]) == 1
    assert "Bonsai.Sgen is not installed" in capsys.readouterr().err


def test_generate_override_skips_version_check(tmp_path: Path, monkeypatch: pytest.MonkeyPatch):
    """The environment variable overrides the generator command and skips the version check."""
    directory = tmp_path / "with space"
    directory.mkdir()
    monkeypatch.setenv("BONSAI_SGEN", _command_line(_fake_generator(directory, "99.0.0")))
    assert cli.main(["generate", "models.derived", "-o", str(tmp_path)]) == 0


@requires_dotnet
def test_generate_matches_code_from_schema_file(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, generator: list[str]
):
    """Code generated from a schema read on standard input is identical to code from its file."""
    schema = write_schema(tmp_path, *schema_types(derived))
    file_output, stdin_output = tmp_path / "file", tmp_path / "stdin"
    subprocess.run([*generator, schema, "-o", file_output, "--serializer", "json"], check=True)
    monkeypatch.setenv("BONSAI_SGEN", _command_line(generator))
    arguments = ["generate", "models.derived", "-o", str(stdin_output), "--serializer", "json"]
    assert cli.main(arguments) == 0
    name = "TestHelper.Derived.Generated.cs"
    assert (stdin_output / name).read_bytes() == (file_output / name).read_bytes()


@requires_dotnet
def test_generate_writes_namespace_folders(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, generator: list[str]
):
    """A namespace placeholder in the output location writes each namespace to its own folder."""
    monkeypatch.setenv("BONSAI_SGEN", _command_line(generator))
    output = str(tmp_path / "{namespace}" / "Generated")
    assert cli.main(["generate", "models.derived", "models.base", "-o", output]) == 0
    assert sorted(path.relative_to(tmp_path).as_posix() for path in tmp_path.rglob("*.cs")) == [
        "TestHelper.Base/Generated/TestHelper.Base.Generated.cs",
        "TestHelper.Derived/Generated/TestHelper.Derived.Generated.cs",
    ]


@requires_dotnet
def test_generate_writes_code_and_schemas_from_settings(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, generator: list[str]
):
    """Generating with a schemas setting writes the schema of each namespace beside its code."""
    monkeypatch.setenv("BONSAI_SGEN", _command_line(generator))
    _write_settings(
        tmp_path,
        'modules = ["models.base"]\noutput = "src/{namespace}"\n'
        'schemas = "schemas"\nserializer = ["yaml"]\n',
    )
    monkeypatch.chdir(tmp_path)
    assert cli.main(["generate"]) == 0
    code = tmp_path / "src" / "TestHelper.Base" / "TestHelper.Base.Generated.cs"
    assert "YamlDotNet" in code.read_text()
    assert (tmp_path / "schemas" / "TestHelper.Base.json").exists()


@requires_dotnet
def test_generate_writes_schemas_beside_code(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, generator: list[str]
):
    """A schemas location matching the output location writes each schema beside its code."""
    monkeypatch.setenv("BONSAI_SGEN", _command_line(generator))
    _write_settings(
        tmp_path,
        'modules = ["models.base"]\noutput = "src/{namespace}"\nschemas = "src/{namespace}"\n',
    )
    monkeypatch.chdir(tmp_path)
    assert cli.main(["generate"]) == 0
    assert sorted(path.name for path in (tmp_path / "src" / "TestHelper.Base").iterdir()) == [
        "TestHelper.Base.Generated.cs",
        "TestHelper.Base.json",
    ]


@requires_dotnet
def test_generator_standard_output_matches_file(tmp_path: Path, generator: list[str]):
    """Code written to the standard output has the same bytes as code written to a file."""
    schema = {"type": "object", "description": "Café", "properties": {"a": {"type": "integer"}}}
    command = [*generator, "--namespace", "Probe"]
    text = json.dumps(schema).encode()
    subprocess.run([*command, "-o", str(tmp_path)], input=text, capture_output=True, check=True)
    piped = subprocess.run([*command, "--stdout"], input=text, capture_output=True, check=True)
    assert piped.stdout == (tmp_path / "Probe.Generated.cs").read_bytes()
    assert "Café".encode() in piped.stdout


@requires_dotnet
def test_generator_standard_output_with_output_location_raises(
    tmp_path: Path, generator: list[str]
):
    """Writing to the standard output and to an output location at once raises an error."""
    command = [*generator, "--namespace", "Probe", "--stdout", "-o", str(tmp_path / "output")]
    result = subprocess.run(command, input=b'{"type": "object"}', capture_output=True)
    assert result.returncode != 0
    assert b"cannot be used together" in result.stderr
    assert not (tmp_path / "output").exists()


@requires_dotnet
def test_generate_code_file_matches_csharp_namespace(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, generator: list[str]
):
    """The file of generated code and its namespace declaration use the C# form of the namespace."""
    module = types.ModuleType("lower_dogs")
    module.SGEN_NAMESPACE = "test_helper.lower_case"  # pyright: ignore[reportAttributeAccessIssue]
    monkeypatch.setitem(sys.modules, "lower_dogs", module)
    exec(
        "from bonsai.sgen import SchemaModel\nclass Dog(SchemaModel):\n    name: str\n",
        module.__dict__,
    )
    monkeypatch.setenv("BONSAI_SGEN", _command_line(generator))
    assert cli.main(["generate", "lower_dogs", "-o", str(tmp_path)]) == 0
    code = tmp_path / "TestHelper.LowerCase.Generated.cs"
    assert "namespace TestHelper.LowerCase" in code.read_text()


def test_generate_failure_writes_nothing(tmp_path: Path, monkeypatch: pytest.MonkeyPatch):
    """A generator failing on one namespace leaves every output unwritten."""
    script = tmp_path / "failing generator.py"
    script.write_text("import sys\nsys.exit(1 if 'TestHelper.Derived' in sys.argv else 0)\n")
    monkeypatch.setenv("BONSAI_SGEN", _command_line([sys.executable, str(script)]))
    output = tmp_path / "output"
    assert cli.main(["generate", "models.base", "models.derived", "-o", str(output)]) == 1
    assert not output.exists()


@requires_dotnet
def test_generate_check_passes_on_generated_outputs(
    tmp_path: Path,
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
    generator: list[str],
):
    """Checking outputs just generated passes and reports nothing."""
    _generate_for_check(tmp_path, monkeypatch, generator)
    capsys.readouterr()
    assert cli.main(["generate", "--check"]) == 0
    assert capsys.readouterr().out == ""


@requires_dotnet
def test_generate_check_ignores_line_endings(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, generator: list[str]
):
    """Outputs differing only in their line endings pass the check."""
    _generate_for_check(tmp_path, monkeypatch, generator)
    for path in (_CHECK_CODE, Path("schemas", "TestHelper.Base.json")):
        text = path.read_bytes().replace(b"\r\n", b"\n")
        path.write_bytes(text.replace(b"\n", b"\r\n"))
    assert cli.main(["generate", "--check"]) == 0


@requires_dotnet
def test_generate_check_reports_missing_outputs(
    tmp_path: Path,
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
    generator: list[str],
):
    """Checking outputs not yet generated reports each one as missing and writes nothing."""
    monkeypatch.setenv("BONSAI_SGEN", _command_line(generator))
    _write_settings(tmp_path, _CHECK_SETTINGS)
    monkeypatch.chdir(tmp_path)
    assert cli.main(["generate", "--check"]) == 1
    assert capsys.readouterr().out.splitlines() == [
        f"missing: {_CHECK_CODE}",
        f"missing: {Path('schemas', 'TestHelper.Base.json')}",
    ]
    assert [path.name for path in tmp_path.iterdir()] == ["pyproject.toml"]


@requires_dotnet
def test_generate_check_reports_changed_outputs(
    tmp_path: Path,
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
    generator: list[str],
):
    """An output whose contents differ from the generated ones is reported as changed."""
    _generate_for_check(tmp_path, monkeypatch, generator)
    with _CHECK_CODE.open("a") as file:
        file.write("// Edited.\n")
    capsys.readouterr()
    assert cli.main(["generate", "--check"]) == 1
    assert capsys.readouterr().out.splitlines() == [f"would change: {_CHECK_CODE}"]


@requires_dotnet
def test_generate_check_reports_stale_code(
    tmp_path: Path,
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
    generator: list[str],
):
    """Generated code in an output folder of a namespace no longer generated is stale."""
    _generate_for_check(tmp_path, monkeypatch, generator)
    stale = Path("src", "TestHelper.Old", "TestHelper.Old.Generated.cs")
    stale.parent.mkdir()
    stale.write_bytes(_CHECK_CODE.read_bytes())
    (stale.parent / "Extensions.cs").write_text("namespace TestHelper.Old {}\n")
    capsys.readouterr()
    assert cli.main(["generate", "--check"]) == 1
    assert capsys.readouterr().out.splitlines() == [f"stale: {stale}"]
    assert stale.exists()
