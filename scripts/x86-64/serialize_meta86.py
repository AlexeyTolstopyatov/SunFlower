#
# This file presents a serialization logic of x86 opcode map
#
# @local_environment: Python 3.12+
# @local_machine: atvlg
#
import json
import pathlib
import re

MODRM_PREFIXES = set("EGMNPQRUVWCDS")

MNEMONIC_OVERRIDES = {
    "JMP-near": "JMP NEAR",
    "JMP-short": "JMP SHORT",
    "JMP-far": "JMP FAR",
    "CALLN": "CALL NEAR",
    "JMPN": "JMP NEAR",
    "CALLF": "CALL FAR",
    # "RETN": "RET",
    "CBW/CWDE/CDQE": "CWDE",
    "CWD/CDQ/CQO": "CDQ",
    "IRET/D/Q": "IRETD",
    "PUSHF/D/Q": "PUSHFD",
    "POPF/D/Q": "POPFD",
    "INS/INSB": "INS",
    "INS/INSW/INSD": "INS",
    "OUTS/OUTSB": "OUTS",
    "OUTS/OUTSW/OUTSD": "OUTS",
    "MOVS/B": "MOVS",
    "MOVS/W/D/Q": "MOVS",
    "CMPS/B": "CMPS",
    "CMPS/W/D": "CMPS",
    "STOS/B": "STOS",
    "STOS/W/D/Q": "STOS",
    "LODS/B": "LODS",
    "LODS/W/D/Q": "LODS",
    "SCAS/B": "SCAS",
    "SCAS/W/D/Q": "SCAS",
    "XLAT/XLATB": "XLATB",
    "FWAIT/WAIT": "WAIT",
    "SEG=ES": "SEG",
    "SEG=CS": "SEG",
    "SEG=SS": "SEG",
    "SEG=DS": "SEG",
    "SEG=FS": "SEG",
    "SEG=GS": "SEG",
}

PREFIX_OPERANDS = {
    "SEG=ES": ["ES"],
    "SEG=CS": ["CS"],
    "SEG=SS": ["SS"],
    "SEG=DS": ["DS"],
    "SEG=FS": ["FS"],
    "SEG=GS": ["GS"],
}

EXCLUDED_EXT_TAGS = {"v", "v1", "ev", "evo", "es", "xop", "o64"}
MANDATORY_PREFIXES = ("66", "F2", "F3")


def has_modrm(operands: list[str]) -> bool:
    return any(
        sub and sub[0] in MODRM_PREFIXES and not sub.startswith("ST")
        for op in operands
        for sub in op.split("/")
    )


def clean_mnemonic(mnem: str) -> str:
    if mnem in MNEMONIC_OVERRIDES:
        return MNEMONIC_OVERRIDES[mnem]
    if "/" in mnem and not mnem.startswith("Grp"):
        return mnem.split("/", 1)[0].strip()
    return mnem


def clean_operands(ops: list[str]) -> list[str]:
    reg_64_map = {
        "rAX/r8": "rAX", "rCX/r9": "rCX", "rDX/r10": "rDX", "rBX/r11": "rBX",
        "rSP/r12": "rSP", "rBP/r13": "rBP", "rSI/r14": "rSI", "rDI/r15": "rDI",
        "AL/R8L": "AL", "CL/R9L": "CL", "DL/R10L": "DL", "BL/R11L": "BL",
        "AH/R12L": "AH", "CH/R13L": "CH", "DH/R14L": "DH", "BH/R15L": "BH",
    }
    res = []
    for op in map(str.strip, ops):
        if not op:
            continue
        if op in reg_64_map:
            res.append(reg_64_map[op])
        elif "/" in op:
            res.append(op.split("/", 1)[0].strip())
        else:
            res.append(op)
    return res


def extract_variants_meta_686(raw_def: str) -> list[tuple[str, list[str]]]:
    """
    Extracts all valid instructions for pseudo PC 32-bit 
    
    Includes SSE/SSE2/SSE3 + 66/F2/F3 and virtual machine instructions).
    """
    valid = []
    for part in raw_def.split("|"):
        part = part.strip()
        if not part:
            continue

        tags = re.findall(r"\(([^)]+)\)", part)
        clean = re.sub(r"\([^)]+\)", "", part).strip()

        if any(t in EXCLUDED_EXT_TAGS for t in tags):
            continue
        # Отсекаем Intel MPX и редкие 66&F2 дубликаты CRC32
        if clean.startswith("BND") or "66&F2" in tags:
            continue

        valid.append((clean, tags))

    return valid


def parse_tables(input_path: pathlib.Path):
    tables, groups = {}, {}
    curr_type, curr_name = None, None

    with open(input_path, "r", encoding="utf-8") as f:
        for raw_line in f:
            line = raw_line.strip()
            if not line or line.startswith("#"):
                continue

            if line.startswith("Table:"):
                _, name = line.split(":", 1)
                curr_type, curr_name = "table", name.strip()
                tables[curr_name] = {}
            elif line.startswith("GrpTable:"):
                _, name = line.split(":", 1)
                curr_type, curr_name = "group", name.strip()
                groups[curr_name] = {}
            elif line == "EndTable":
                curr_type, curr_name = None, None
            elif ":" in line and curr_type:
                if line.startswith(("Referrer:", "AVXcode:", "XOPcode:")):
                    continue
                key, rest = line.split(":", 1)
                if "escape #" not in rest and "#" in rest:
                    rest, _ = rest.split("#", 1)
                target = tables[curr_name] if curr_type == "table" else groups[curr_name]
                target[key.strip().upper()] = rest.strip()

    return tables, groups


def split_mnemonic_operands(clean_text: str) -> tuple[str, list[str]]:
    tokens = clean_text.split(None, 1)
    mnem = tokens[0]
    ops = tokens[1].split(",") if len(tokens) > 1 else []
    return mnem, ops


def build_opcode_key(base_opcode: str, tags: list[str], reg_num: int | None = None) -> str:
    mand_pref = next((p for p in MANDATORY_PREFIXES if p in tags), None)
    prefix_part = f"{mand_pref}:" if mand_pref else ""

    if reg_num is None:
        return f"{prefix_part}{base_opcode}"

    rm_bits = [t for t in tags if re.fullmatch(r"[01]{3}", t)]
    if "11B" in tags and rm_bits:
        modrm_byte = (0b11 << 6) | (reg_num << 3) | int(rm_bits[0], 2)
        return f"{prefix_part}{base_opcode}:{modrm_byte:02X}"

    return f"{prefix_part}{base_opcode}/{reg_num}"


def build_meta_686(input_path: pathlib.Path, output_path: pathlib.Path):
    tables, groups = parse_tables(input_path)
    out_list = []
    seen_keys = set()

    def add_entry(entry: dict):
        key = entry["Opcode"]
        if key not in seen_keys:
            seen_keys.add(key)
            out_list.append(entry)

    target_tables = [
        ("", tables.get("one byte opcode", {})),
        ("0F", tables.get("2-byte opcode (0x0f)", {})),
        ("0F38", tables.get("3-byte opcode 1 (0x0f 0x38)", {})),
        ("0F3A", tables.get("3-byte opcode 2 (0x0f 0x3a)", {})),
    ]

    for prefix_hex, table in target_tables:
        for op_hex, raw_def in table.items():
            if not raw_def:
                continue

            full_opcode = f"{prefix_hex}{op_hex}"

            if raw_def.startswith("escape"):
                if full_opcode in {"0F", "0F38", "0F3A"}:
                    add_entry({
                        "Opcode": full_opcode,
                        "Reg": None,
                        "Mnemonic": full_opcode,
                        "Operands": [],
                        "ModRM": False,
                        "IsPrefix": True,
                    })
                continue

            variants = extract_variants_meta_686(raw_def)
            if not variants:
                continue

            for clean, tags in variants:
                raw_mnem, raw_ops = split_mnemonic_operands(clean)

                if "Prefix" in tags:
                    add_entry({
                        "Opcode": full_opcode,
                        "Reg": None,
                        "Mnemonic": clean_mnemonic(raw_mnem),
                        "Operands": PREFIX_OPERANDS.get(raw_mnem, []),
                        "ModRM": False,
                        "IsPrefix": True,
                    })
                    break

                ops = clean_operands(raw_ops)

                if raw_mnem in groups:
                    add_entry({
                        "Opcode": full_opcode,
                        "Reg": None,
                        "Mnemonic": "",
                        "Operands": [],
                        "ModRM": True,
                        "IsPrefix": False,
                    })

                    for reg_key, grp_def in groups[raw_mnem].items():
                        if not grp_def or not reg_key.isdigit():
                            continue

                        reg_num = int(reg_key)
                        grp_variants = extract_variants_meta_686(grp_def)

                        for g_clean, g_tags in grp_variants:
                            g_raw_mnem, g_raw_ops = split_mnemonic_operands(g_clean)
                            g_ops = clean_operands(g_raw_ops) if g_raw_ops else ops
                            op_key = build_opcode_key(full_opcode, g_tags, reg_num)

                            add_entry({
                                "Opcode": op_key,
                                "Reg": reg_num,
                                "Mnemonic": clean_mnemonic(g_raw_mnem),
                                "Operands": g_ops,
                                "ModRM": True,
                                "IsPrefix": False,
                            })
                else:
                    # just NOP because of PAUSE handles through F3
                    if full_opcode == "90" and "F3" in tags:
                        continue

                    op_key = build_opcode_key(full_opcode, tags, None)
                    add_entry({
                        "Opcode": op_key,
                        "Reg": None,
                        "Mnemonic": clean_mnemonic(raw_mnem),
                        "Operands": ops,
                        "ModRM": has_modrm(ops),
                        "IsPrefix": False,
                    })

    with open(output_path, "w", encoding="utf-8") as f:
        json.dump(out_list, f, indent=2)


if __name__ == "__main__":
    base_dir = pathlib.Path(__file__).resolve().parent
    build_meta_686(
        base_dir / "x86-opcode-map.txt",
        base_dir / "opcodes686.json",
    )
