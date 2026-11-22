# Each layout: list of (z, dx, dy, rows) where rows use 'X' for a tile; one char = one tile (2 half-units).
L = {}
L['arch'] = [(0,0,0,"XXXXXXXX|XX....XX|XX....XX|XX....XX|XX....XX"), (1,2,0,"XXXXXX"), (1,0,2,"X......X|X......X|X......X"), (2,4,0,"XXXX")]
L['cross'] = [(0,0,0,"..XXXX..|..XXXX..|XXXXXXXX|XXXXXXXX|..XXXX..|..XXXX.."), (1,4,4,"XX|XX"), (1,0,4,"X......X|X......X"), (2,4,4,"XX")]
L['hourglass'] = [(0,0,0,"XXXXXXXX|.XXXXXX.|..XXXX..|...XX...|..XXXX..|.XXXXXX.|XXXXXXXX"), (1,2,1,"XXXXXX|.XXXX.|......|......|......|.XXXX.|XXXXXX")]
L['lantern'] = [(0,0,0,"..XXXX..|.XXXXXX.|XXXXXXXX|XXXXXXXX|XXXXXXXX|.XXXXXX.|..XXXX.."), (1,2,2,".XXXX.|XXXXXX|XXXXXX|XXXXXX|.XXXX."), (2,4,4,".XX.|XXXX|.XX.")]
L['towers'] = [(0,0,0,"XX.XX.XX|XX.XX.XX|XX.XX.XX|XX.XX.XX"), (1,0,0,"XX.XX.XX|XX.XX.XX|XX.XX.XX"), (2,0,0,"XX....XX|XX....XX"), (2,6,0,"XX|XX"), (3,0,0,"XX....XX")]
L['butterfly'] = [(0,0,0,"XX....XX|XXX..XXX|XXXXXXXX|XXX..XXX|XX....XX"), (1,1,1,"X.....X|XX...XX|X.....X"), (1,6,3,"XX|XX")]
L['rings'] = [(0,0,0,"XXXXXXXX|X......X|X.XXXX.X|X.XXXX.X|X......X|XXXXXXXX"), (1,0,0,"XXXXXXXX"), (1,0,10,"XXXXXXXX"), (1,5,5,"XXX"), (2,7,5,"X"), (2,0,0,"X......X")]
L['pagoda'] = [(0,0,0,"XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX"), (1,1,1,"XXXXXXX|.......|XXXXXXX|.......|"), (2,2,2,"XXXXXX|......|XXXXXX"), (3,5,3,"XX")]
L['steps'] = [(0,0,0,"XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX"), (1,0,0,"XXXXXX..|XXXXXX..|XXXX....|XXXX....|XX......"), (2,0,0,"XXXX|XXXX|XX"), (3,0,0,"XX")]
L['gate'] = [(0,0,0,"XXX..XXX|XXX..XXX|XXXXXXXX|XXX..XXX|XXX..XXX|XXX..XXX"), (1,0,0,"XXX..XXX|XXX..XXX|........|XXX..XXX"), (1,6,4,"XX"), (2,2,0,"X....X|X....X|......|X....X")]
L['flower'] = [(0,0,0,"..XXXX..|.XXXXXX.|XXXXXXXX|XXXXXXXX|.XXXXXX.|..XXXX.."), (1,5,3,"XXX|XXX"), (1,4,0,"XX"), (1,4,10,"XX"), (1,0,4,"X|X"), (1,14,4,"X|X"), (2,7,4,"X|X")]
L['dragon'] = [(0,0,0,"XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX|XXXXXXXX"), (1,2,2,"XXXXXX|XXXXXX|XXXXXX|XXXXXX|XXXXXX"), (2,4,4,"XXXX|XXXX|XXXX"), (3,6,6,"XX"), (3,5,7,"")]

def slots(spec):
    out = []
    for z, dx, dy, rows in spec:
        for r, row in enumerate(rows.split('|')):
            for c, ch in enumerate(row):
                if ch == 'X': out.append((dx + c * 2, dy + r * 2, z))
    return out

if __name__ == '__main__':
    for k, v in L.items():
        s = slots(v); xs = [a for a, b, c in s]; ys = [b for a, b, c in s]
        print(f'{k:10s} tiles={len(s):3d} even={len(s)%2==0} width={(max(xs)-min(xs))//2+1} height={(max(ys)-min(ys))//2+1} layers={max(c for a,b,c in s)+1}')
