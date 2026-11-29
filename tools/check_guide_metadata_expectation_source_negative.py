#!/usr/bin/env python3
"""PT108: in-memory reviewed-guide test expectation regressions; NOT xUnit."""
from pathlib import Path
import json
from check_native_guide import opening_test_matches_reviewed_bundle as valid

ROOT = Path(__file__).resolve().parents[1]


def run():
    path = ROOT / 'dotnet/Area11.Tests/GuideLibraryTests.cs'
    raw = path.read_bytes(); source = raw.decode()
    bundle = json.loads((ROOT / 'docs/guide/guide-source.json').read_text())
    assert valid(source, bundle)
    mutations = [
        ('stale R3', source.replace('Assert.Equal("R7", packaged.Version);', 'Assert.Equal("R3", packaged.Version);')),
        ('self-derived edition', source.replace('Assert.Equal("R7", packaged.Version);', 'Assert.Equal(packaged.Version, packaged.Version);')),
        ('stale date', source.replace('Assert.Equal("2026-11-10", packaged.Date);', 'Assert.Equal("2026-11-09", packaged.Date);')),
        ('synthetic six-root assertion removed', source.replace('Assert.Equal(6, Read(Bundle()).Roots.Count);', '')),
        ('packaged six-root assertion removed', source.replace('Assert.Equal(6, packaged.Roots.Count);', '')),
        ('wrong root order', source.replace('"money", "system", "basics" },', '"money", "basics", "system" },')),
    ]
    for topic in ('sales.no-bill', 'system.settings.printing', 'basics.login'):
        token = f'Assert.NotEmpty(packaged.Find("{topic}")!.Blocks);'
        mutations.append(('drop sample '+topic, source.replace(token, '')))
    for label, changed in mutations:
        assert changed != source and not valid(changed, bundle), label
        print('REJECT', label)
    assert path.read_bytes() == raw
    print('PASS: 9 in-memory guide expectation mutations rejected; NOT C#/WPF execution.')


if __name__ == '__main__':
    run()
