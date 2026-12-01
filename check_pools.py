"""核查：每个象征的池归属、必要地位、张数——用于校对 game.md。"""
import io
import sys

sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding="utf-8")

from sim.presets import v_simple, v4

for tag, rs in (("简易模式", v_simple()), ("进阶模式", v4())):
    print(f"== {tag} ==  牌堆 {sum(rs.card_counts().values())} 张 / {len(rs.symbols)} 种 / {len(rs.schools)} 派")
    counts = rs.card_counts()
    for k, s in rs.symbols.items():
        pools = [sc.cn for sc in rs.schools.values() if k in sc.pool]
        reqs = [sc.cn for sc in rs.schools.values()
                if k in sc.req or any(k in g for g in sc.req_any)]
        print("  %-4s x%-2d 池数=%d  %-30s 必要=%s"
              % (s.cn, counts[k], len(pools), "/".join(pools) or "-",
                 "/".join(reqs) or "-"))
    for k, sc in rs.schools.items():
        print("   流派 %-5s 必要=%-14s 池=%s"
              % (sc.cn,
                 "+".join(rs.symbols[x].cn for x in sc.req)
                 + "".join("+(" + "|".join(rs.symbols[y].cn for y in g) + ")"
                           for g in sc.req_any),
                 "/".join(rs.symbols[x].cn for x in sc.pool)))
    print()
