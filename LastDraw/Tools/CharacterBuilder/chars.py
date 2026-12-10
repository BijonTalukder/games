def pal(hat, band, vest, belt, bandana, glove, brass=(0.72, 0.58, 0.30)):
    return dict(hat=hat, band=band, brass=brass, vest=vest, belt=belt, bandana=bandana, glove=glove)
CAU = {"asian": 0.0, "caucasian": 1.0, "african": 0.0}
CHARS = {
 # the hero: brown hat, leather vest, red bandana, sheriff star
 "Jack": dict(seed=1, scale=0.102, macro=dict(gender=1.0, age=0.60, muscle=0.72, weight=0.48), skin="middleage_caucasian_male", brows="eyebrow001", hair="short02", suit="male_casualsuit01",
   skin_tint=(1.0, 0.93, 0.86), beard=0.85, beard_col=(0.13, 0.085, 0.06), hair_col=(0.22, 0.15, 0.10),
   shirt=(0.80, 0.74, 0.62), pants=(0.33, 0.25, 0.19), boots=(0.30, 0.19, 0.11), badge=True,
   palette=pal((0.36, 0.23, 0.14), (0.16, 0.10, 0.07), (0.34, 0.21, 0.12), (0.20, 0.12, 0.07), (0.55, 0.13, 0.10), (0.22, 0.14, 0.09))),
 # duel enemy / saloon outlaw: black hat, dark shirt, heavy black beard
 "Outlaw": dict(seed=2, scale=0.103, macro=dict(gender=1.0, age=0.56, muscle=0.80, weight=0.62), skin="middleage_caucasian_male", brows="eyebrow006", hair="short04", suit="male_casualsuit01",
   skin_tint=(0.94, 0.84, 0.76), beard=0.95, beard_col=(0.05, 0.045, 0.04), hair_col=(0.07, 0.06, 0.055), iris=(0.75, 0.80, 0.70),
   shirt=(0.36, 0.14, 0.12), pants=(0.16, 0.15, 0.16), boots=(0.10, 0.08, 0.07),
   palette=pal((0.10, 0.09, 0.09), (0.45, 0.10, 0.08), (0.13, 0.11, 0.10), (0.30, 0.19, 0.10), (0.10, 0.10, 0.11), (0.09, 0.08, 0.08))),
 # well outlaw: young, thin, tan hat, no vest, thin stubble
 "Outlaw2": dict(seed=3, scale=0.099, macro=dict(gender=1.0, age=0.44, muscle=0.45, weight=0.34), skin="young_caucasian_male", brows="eyebrow003", hair="short01", suit="male_casualsuit01",
   skin_tint=(1.0, 0.90, 0.80), beard=0.40, beard_col=(0.30, 0.20, 0.12), hair_col=(0.42, 0.28, 0.14), iris=(0.70, 0.90, 1.15), vest=False,
   shirt=(0.36, 0.43, 0.34), pants=(0.40, 0.33, 0.24), boots=(0.22, 0.14, 0.09),
   palette=pal((0.62, 0.50, 0.33), (0.30, 0.18, 0.10), (0.3, 0.2, 0.1), (0.24, 0.15, 0.08), (0.80, 0.68, 0.30), (0.40, 0.28, 0.16))),
 # stable outlaw: big, dark-skinned, grey hat, blue shirt, brown vest
 "Outlaw3": dict(seed=4, scale=0.105, macro=dict(gender=1.0, age=0.58, muscle=0.85, weight=0.78), race={"asian": 0.0, "caucasian": 0.0, "african": 1.0}, skin="middleage_african_male", brows="eyebrow008", hair="afro01", suit="male_casualsuit01",
   beard=0.75, beard_col=(0.03, 0.03, 0.03), iris=(0.9, 0.7, 0.5),
   shirt=(0.26, 0.34, 0.46), pants=(0.25, 0.20, 0.16), boots=(0.14, 0.10, 0.08),
   palette=pal((0.33, 0.33, 0.34), (0.10, 0.10, 0.10), (0.42, 0.28, 0.15), (0.14, 0.10, 0.07), (0.16, 0.30, 0.40), (0.15, 0.11, 0.08))),
 # Silas Reed: old, grey, all in black
 "Silas": dict(seed=5, scale=0.102, macro=dict(gender=1.0, age=0.80, muscle=0.55, weight=0.45), skin="old_caucasian_male", brows="eyebrow002", hair="short02", suit="male_casualsuit01",
   skin_tint=(0.98, 0.93, 0.90), beard=0.55, beard_col=(0.55, 0.54, 0.53), hair_col=(0.66, 0.66, 0.66), iris=(0.65, 0.85, 1.1),
   shirt=(0.78, 0.78, 0.76), pants=(0.09, 0.09, 0.10), boots=(0.07, 0.06, 0.06),
   palette=pal((0.07, 0.07, 0.08), (0.55, 0.55, 0.55), (0.08, 0.08, 0.09), (0.10, 0.08, 0.07), (0.10, 0.10, 0.12), (0.07, 0.07, 0.07), brass=(0.75, 0.75, 0.78))),
}
