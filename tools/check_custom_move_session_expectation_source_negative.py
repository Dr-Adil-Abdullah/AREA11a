#!/usr/bin/env python3
"""PT107: bounded in-memory assertion-preservation probe, NOT xUnit execution."""
from pathlib import Path
import hashlib

ROOT = Path(__file__).resolve().parents[1]
PATH = ROOT / 'dotnet/Area11.Tests/CustomDefinitionMoveOutcomeTests.cs'
START = '    public void CurrentSessionOwnerAndStoredAuditNameAreCheckedBeforeBoundaryDecision()'
END = '\n    [Theory]'
TOKENS = (
    'Assert.Equal("The account or password/PIN changed. Sign in again.", denied.Error);',
    'NoCommit(denied);',
    'Assert.Contains("owner", nonOwner.Error!);',
    'NoCommit(nonOwner);',
    'Assert.Equal("The authenticated session is no longer valid. Sign in again.", replay.Error);',
    'NoCommit(replay);',
)


def valid(source):
    body = source.split(START, 1)[1].split(END, 1)[0]
    return (all(t in body for t in TOKENS)
            and body.count('Assert.Equal(before, f.State());') == 4
            and body.count('Assert.Equal(audits, f.Audits());') == 3
            and 'auth.Login("Synthetic current owner", "area11")' in body
            and body.index('NoCommit(denied);') < body.index('var manager =')
            < body.index('NoCommit(nonOwner);') < body.index('var replay ='))


def run():
    raw = PATH.read_bytes(); source = raw.decode(); assert valid(source)
    body_start = source.index(START); body_end = source.index(END, body_start)
    body = source[body_start:body_end]
    mutations = [(t, source[:body_start] + body.replace(t, '', 1) + source[body_end:]) for t in TOKENS]
    mutations += [('drop state invariant', source[:body_start] + body.replace('Assert.Equal(before, f.State());', '', 1) + source[body_end:]),
                  ('drop audit invariant', source[:body_start] + body.replace('Assert.Equal(audits, f.Audits());', '', 1) + source[body_end:])]
    for label, changed in mutations:
        assert changed != source and not valid(changed), label
        print('REJECT', label)
    assert PATH.read_bytes() == raw
    print('PASS: 8 in-memory assertion-removal mutations rejected; NOT C#/Windows execution.')
    print('TestSHA256', hashlib.sha256(raw).hexdigest())


if __name__ == '__main__':
    run()
