"""Validate native MTP evidence in place. Never print case data or upload TRX."""
from pathlib import Path
import subprocess
import sys
import xml.etree.ElementTree as ET


def verify(root):
    definitions = {}
    for test in root.findall("./{*}TestDefinitions/{*}UnitTest"):
        identity = (test.get("id"), test.find("{*}Execution").get("id"))
        if not all(identity) or identity in definitions:
            raise ValueError("Invalid test identity")
        definitions[identity] = test

    count = 0
    for result in root.findall("./{*}Results/{*}UnitTestResult"):
        identity = (result.get("testId"), result.get("executionId"))
        test = definitions.pop(identity, None)
        if test is None or result.get("outcome") != "Passed":
            raise ValueError("Unmatched or unsuccessful execution")
        values = {"Description": test.findtext("{*}Description")}
        for prop in test.findall(".//{*}Property"):
            values[prop.findtext("{*}Key")] = prop.findtext("{*}Value")
        for category in test.findall(".//{*}TestCategoryItem"):
            values["Category"] = category.get("TestCategory")
        for key in ("Description", "Category", "Scenario"):
            if not (values.get(key) or "").strip():
                raise ValueError("Missing " + key)
        count += 1
    if definitions or not count:
        raise ValueError("Incomplete execution evidence")
    return count


def require_failure(root):
    try:
        verify(root)
    except ValueError:
        return
    raise AssertionError("Invalid native evidence accepted")


def mutations(root):
    test = root.find("./{*}TestDefinitions/{*}UnitTest")
    for key in ("Description", "Category", "Scenario"):
        parents = {child: parent for parent in test.iter() for child in parent}
        moved = []
        for child, parent in parents.items():
            tag = child.tag.split("}")[-1]
            if (tag == key or (key == "Category" and tag == "TestCategoryItem")
                    or (tag == "Property" and child.findtext("{*}Key") == key)):
                parent.remove(child)
                root.append(child)
                moved.append((parent, child))
        require_failure(root)
        for parent, child in moved:
            root.remove(child)
            parent.append(child)
    result = root.find("./{*}Results/{*}UnitTestResult")
    for key in ("testId", "executionId", "outcome"):
        original = result.get(key)
        result.set(key, "invalid")
        require_failure(root)
        result.set(key, original)


def check_ignore():
    for path in ("engineering-evidence/x", "consolidated/x", "test-details.json",
                 "test-summary.json", "test-report.html", "test-report.md", "result.trx",
                 "src/Azesp.TestOps/ApiRunner.cs", "packages.lock.json"):
        expected = int(path.endswith((".cs", ".lock.json")))
        if subprocess.run(["git", "check-ignore", "--no-index", "-q", path]).returncode != expected:
            raise ValueError("Incorrect ignore rule for " + path)


if __name__ == "__main__":
    check_ignore()
    path, = Path(sys.argv[1]).rglob("*.trx")
    root = ET.parse(path).getroot()
    count = verify(root)
    mutations(root)
    print(f"Verified {count} passing native executions, metadata mutations and ignore controls")
