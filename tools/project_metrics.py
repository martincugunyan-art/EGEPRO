#!/usr/bin/env python3
"""Report repository-owned source metrics without generated files or dependencies.

Declared catalog tasks and finite parameterized variants are reported separately.
The generator manifest is read from its C# declaration so the report stays reproducible.
"""

from collections import Counter
import json
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
SOURCE_ROOTS = (ROOT / "src", ROOT / "tests")
SOURCE_EXTENSIONS = {".cs", ".xaml", ".sql"}
SUBJECT_PREFIXES = {"Mathematics": "math-", "Russian": "rus-", "Informatics": "info-"}


def nonempty_lines(path: Path) -> int:
    return sum(bool(line.strip()) for line in path.read_text(encoding="utf-8").splitlines())


def generator_metrics() -> tuple[list[str], int]:
    path = ROOT / "src/EgeUltra.Core/Content/ParameterizedTaskGenerator.cs"
    if not path.exists():
        return [], 0
    text = path.read_text(encoding="utf-8")
    manifest = re.search(r"SupportedTopicIds\s*=\s*\{(.*?)\};", text, re.DOTALL)
    variants = re.search(r"VariantsPerLevel\s*=\s*(\d+)\s*;", text)
    topics = re.findall(r'"([^"]+)"', manifest.group(1)) if manifest else []
    return topics, int(variants.group(1)) if variants else 0


def content_metrics() -> tuple[dict[str, dict[str, int]], list[str], int]:
    generated_topics, variants = generator_metrics()
    result = {}
    for subject, prefix in SUBJECT_PREFIXES.items():
        directory = ROOT / "src" / f"EgeUltra.{subject}" / "Content"
        text = "\n".join(path.read_text(encoding="utf-8") for path in directory.rglob("*.cs"))
        # Each subject has one helper declaration with the same name as its calls.
        topics = len(re.findall(r"\bAddLearningTopic\s*\(", text)) - 1
        declared_tasks = len(re.findall(r"\bAddLearningTask\s*\(", text)) - 1
        bosses = len(re.findall(r"\bAddBoss\s*\(", text))
        parameterized_topics = sum(topic.startswith(prefix) for topic in generated_topics)
        generated_tasks = parameterized_topics * 5 * variants
        result[subject] = {
            "topics": topics,
            "tasks": declared_tasks,
            "generated_tasks": generated_tasks,
            "total_tasks": declared_tasks + generated_tasks,
            "bosses": bosses,
            "parameterized_topics": parameterized_topics,
        }
    return result, generated_topics, variants


def main() -> None:
    files = sorted(
        path
        for root in SOURCE_ROOTS
        for path in root.rglob("*")
        if path.is_file() and path.suffix in SOURCE_EXTENSIONS
    )
    by_extension = Counter()
    for path in files:
        by_extension[path.suffix] += nonempty_lines(path)
    content, generated_topics, variants = content_metrics()
    totals = {
        key: sum(subject[key] for subject in content.values())
        for key in ("topics", "tasks", "generated_tasks", "total_tasks", "bosses", "parameterized_topics")
    }
    report = {
        "files": len(files),
        "nonempty_lines": sum(by_extension.values()),
        "nonempty_by_extension": dict(sorted(by_extension.items())),
        "csharp_files": sum(path.suffix == ".cs" for path in files),
        "xaml_files": sum(path.suffix == ".xaml" for path in files),
        "view_models_including_main": len(list((ROOT / "src/EgeUltra.App/ViewModels").glob("*ViewModel.cs"))),
        "views": len(list((ROOT / "src/EgeUltra.App/Views").glob("*View.xaml"))),
        "facts": sum(path.read_text(encoding="utf-8").count("[Fact]") for path in (ROOT / "tests").rglob("*.cs")),
        "content": content,
        "content_totals": totals,
        "parameterized_generator": {
            "supported_topics": generated_topics,
            "variants_per_level": variants,
            "levels": 5,
        },
    }
    print(json.dumps(report, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
