#!/usr/bin/env python3
"""Report repository-owned source metrics without generated files or dependencies."""

from collections import Counter
import json
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
SOURCE_ROOTS = (ROOT / "src", ROOT / "tests")
SOURCE_EXTENSIONS = {".cs", ".xaml", ".sql"}


def nonempty_lines(path: Path) -> int:
    return sum(bool(line.strip()) for line in path.read_text(encoding="utf-8").splitlines())


def content_metrics() -> dict[str, dict[str, int]]:
    result = {}
    for subject in ("Mathematics", "Russian", "Informatics"):
        directory = ROOT / "src" / f"EgeUltra.{subject}" / "Content"
        text = "\n".join(path.read_text(encoding="utf-8") for path in directory.rglob("*.cs"))
        # Each subject has one helper declaration with the same name as its calls.
        topics = len(re.findall(r"\bAddLearningTopic\s*\(", text)) - 1
        tasks = len(re.findall(r"\bAddLearningTask\s*\(", text)) - 1
        bosses = len(re.findall(r"\bAddBoss\s*\(", text))
        result[subject] = {"topics": topics, "tasks": tasks, "bosses": bosses}
    return result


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
    content = content_metrics()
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
        "content_totals": {
            key: sum(subject[key] for subject in content.values())
            for key in ("topics", "tasks", "bosses")
        },
    }
    print(json.dumps(report, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
