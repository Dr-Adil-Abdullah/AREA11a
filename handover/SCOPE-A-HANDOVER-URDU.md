# Scope A handover — A1 تا A7

> یہ ہینڈور صرف documentation/handover کے لیے ہے۔ اس pass میں نیا code نہیں لکھا گیا۔
> Branch: `arena/b6be4952-area11a`۔ `main` میں merge نہیں کیا گیا اور real shop data/`ProgramData` نہیں چھوا گیا۔

## منظور شدہ منبع

- Owner request کی project-docs کاپی: [../docs/OWNER-REQUEST-AND-HANDOVER-2026-12-18.md](../docs/OWNER-REQUEST-AND-HANDOVER-2026-12-18.md)
- Owner request کی handover کاپی: [OWNER-REQUEST-AND-HANDOVER-2026-12-18.md](OWNER-REQUEST-AND-HANDOVER-2026-12-18.md)
- مکمل اردو رپورٹ: [../docs/SCOPE-A-REPORT-URDU.md](../docs/SCOPE-A-REPORT-URDU.md)

Owner نے Scope A (A1–A7) کی implementation کی اجازت دی؛ صرف Purchase کے **B1/B2** کو Next-only رکھا گیا۔

## A1 تا A7 کی موجودہ حالت

| حصہ | source میں کیا ہے | باقی حد |
|---|---|---|
| **A1 — selected product** | Stock List/Cards اور POS/Purchase/Audit-location product pickers میں shared selection styling۔ | اصل owner-PC پر ہر screen کی visual acceptance باقی۔ |
| **A2 — Close Product** | Products header سے Close Selected ہٹا؛ Product Edit footer اور right-click میں Close/Open Product موجود۔ | اصل editor/right-click workflow کی owner-PC acceptance باقی۔ |
| **A3 — چھوٹی screen** | Products filters/actions الگ WrapPanels میں؛ secondary actions More میں؛ synthetic widths پاس۔ | اصل small/large screen پر manual test باقی؛ synthetic CI physical acceptance نہیں۔ |
| **A4 — Cards/List** | Stock میں Cards/List اور `stock.view` preference؛ دونوں views میں selected product واضح۔ | دیگر main screens پر shared Cards/List rollout کی الگ verification باقی۔ |
| **A5 — Sort by** | Approved nine fields اور واضح direction labels؛ Never Sold۔ | اصل Products UI پر owner-PC acceptance باقی۔ |
| **A6 — Filter** | Approved nine choices؛ Filter/Sort آزاد؛ Clear filter اور More → Clear sort۔ | Low Stock/Out of Stock کا zero-stock overlap موجودہ rule ہے؛ اصل UI acceptance باقی۔ |
| **A7 — existing batch location** | Product Edit → Locations میں existing batch/Cabinet/Bin/quantity اور Save product؛ explicit same-batch move اور owner-only Manual unassign۔ | اصل owner-PC/real-data acceptance باقی؛ PhysicalAudit legacy inline-assignment disposition الگ unresolved۔ |

## Validation جو حقیقت میں ہوا

- Validation code commit: `bca9b1a0`۔
- Windows CI [52551342775](https://github.com/Dr-Adil-Abdullah/AREA11a/actions/runs/52551342775): **success**۔
- Synthetic xUnit: **5039 passed / 0 failed / 0 skipped**۔
- Static repository checks: **176 checks، کوئی problem نہیں**۔
- WPF page renderer smoke pass؛ Products layout smoke نے **1100/700/480/320 px** checks شامل کیے۔
- اس handover/docs commit میں code یا test count تبدیل نہیں ہوا۔ یہ synthetic CI evidence ہے، owner-PC/manual acceptance نہیں۔

## اگلا قدم اور حدود

1. اصل owner-PC پر A1–A7 کے interactions اور small/large screen layout کی manual acceptance کریں؛ خاص طور پر A3، A4 اور A7۔
2. دیگر main screens پر Cards/List کے shared rollout کی verification الگ سے کریں؛ ہر screen کا نیا design خود سے نہ بنائیں۔
3. PhysicalAudit کے legacy inline-assignment path کا الگ review/disposition باقی ہے؛ اسے Product Edit → Locations کے visible workflow سے خلط نہ کریں۔
4. **B1/B2 صرف Next-only** ہیں؛ اس pass میں ان کا code نہیں لکھا گیا۔
5. کوئی real shop database migration/rehearsal، `ProgramData` change، installer/release یا `main` merge اس handover سے authorize نہیں ہوتا۔

## اس pass میں شامل documents

- `docs/OWNER-REQUEST-AND-HANDOVER-2026-12-18.md`
- `handover/OWNER-REQUEST-AND-HANDOVER-2026-12-18.md`
- `docs/SCOPE-A-REPORT-URDU.md`
- `handover/SCOPE-A-HANDOVER-URDU.md`
