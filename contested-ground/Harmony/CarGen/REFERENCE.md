# Real-vehicle reference for the six car profiles

Each section below covers one real vehicle (built roughly 2015–2023) that stands in for one of the six car types. It gives the manufacturer dimensions and then a side profile you can turn straight into a parametric outline. The cars in the mod are unbranded, so take the proportions from these vehicles, not the brand details.

## Conventions

- All numbers are in metres.
- **x** is the distance back from the most forward point of the front bumper. **y** is the height above the ground.
- The front axle sits at x = front overhang. The rear axle sits at x = front overhang + wheelbase.
- Tyre radius is rim diameter / 2 + aspect ratio × tread width. For example, 225/40R18 gives 0.2286 + 0.090 = 0.319 m.
- Windshield rake is measured from horizontal along the side-view A-pillar line, from the cowl point to the windshield-top point.

### Source codes

| Code | Meaning |
|---|---|
| **S** | Official manufacturer figure (press kit, spec sheet or body-builder book), or the rental company's own figure for the U-Haul box. |
| **3P** | Figure from a third-party spec site. |
| **D** | Calculated from S or 3P figures. The arithmetic is shown. |
| **P** | Estimated from the reference photo (see "How the photo points were measured"). Expect about ±5 cm between the axles and ±10 cm at the bumpers, the nose and the roof ends. Expect more error on the pickup and the van, because those photos are slightly three-quarter views. |
| **E** | My own estimate where neither specs nor the photo settle it. The reasoning is given in the row. |

### How the photo points were measured

The photos are from Wikimedia Commons; the files are listed at the end. For each photo I read the pixel positions of the wheel centres, the tyre contact patches, the bumper ends and the roof top. I then fitted those pixels to the official length, overhangs, wheelbase and height, so the photo is scaled to the spec:

- For the near-square side views (hatchback, sedan, wagon), I used a piecewise-linear fit along the length. It runs bumper → front axle → rear axle → bumper.
- For the slightly three-quarter views (pickup, van, box truck), I used a one-dimensional perspective fit. It is calibrated on the two wheel centres plus the ratio between the front and rear rim heights.
- Heights are measured from the ground line between the two tyre contact patches. They are scaled so the roof top lands on the official height.

Points whose x is given as "–" are heights only.

---

## 1. Compact hatchback: Toyota Corolla Hatchback (E210, 2019–2022)

I used the Corolla hatch rather than the Golf because Toyota publishes the front and rear overhangs. VW only publishes overhang angles. The Golf Mk8 is almost the same size: 4.284 m long, 2.636 m wheelbase, 1.456 m high, 1.789 m wide, with 1.549/1.519 m track (3P, auto-data.net).

### Dimensions

| Item | Value | Src | Note |
|---|---|---|---|
| Overall length | 4.370 | S | Toyota UK. The US car is 172.0 in (4.369 m). |
| Width without mirrors | 1.790 | S | |
| Height | 1.435 | S | |
| Wheelbase | 2.640 | S | |
| Front / rear track | 1.530 / 1.544 | S | |
| Ground clearance | 0.135 | S | |
| Front overhang | 0.935 | S | |
| Rear overhang | 0.795 | S | Check: 0.935 + 2.640 + 0.795 = 4.370. |
| Front / rear axle x | 0.935 / 3.575 | D | |
| Tyres | 205/55R16, 225/45R17, 225/40R18 | S | |
| Tyre radius | **0.319** (18 in); 0.317 (17 in); 0.316 (16 in) | D | |
| Windshield rake | **~24°** | P | |

### Side profile

The reference photo is a Japanese-market Corolla Sport (the same body) on 18-inch wheels.

| Point | x | y | Src |
|---|---|---|---|
| Front bumper, most forward point | 0.00 | 0.68 | P |
| Front bumper bottom (lip) | 0.10 | 0.22 | P |
| Front bumper top / grille top | 0.03 | 0.78 | P |
| Headlight top / top of nose | 0.15 | 0.82 | P |
| Hood front edge | 0.13 | 0.84 | P |
| Cowl (windshield base) | 1.25 | 1.06 | P |
| Windshield top (roof starts) | 2.02 | 1.40 | P |
| Roof highest point | 2.75 | 1.435 | S/P |
| Roof end at rear (spoiler tip) | 3.72 | 1.34 | P |
| Hatch glass base | 4.05 | 1.04 | P |
| Hatch top | = spoiler tip | | P |
| Taillight / upper rear corner | 4.20 | 0.95 | P |
| Rear bumper top | 4.32 | 0.78 | P |
| Rear bumper, most rearward point | 4.37 | 0.60 | S/P |
| Rear bumper bottom | 4.29 | 0.22 | P |
| Beltline, front door (at mirror → rear edge) | 1.58 → 2.54 | 0.96 → 0.98 | P |
| Beltline, rear door | 3.08 | 1.02 | P |
| Beltline at C-pillar (window kick-up) | 3.48 | 1.07 | P |
| Front door, front edge | 1.43 | – | P |
| B-pillar (front door rear edge / rear door front edge) | 2.56 | – | P |
| Rear door, rear edge (mid-height; wraps over the arch) | 3.33 | – | P |
| Visible sill bottom | – | 0.19 | P (camera height hides the true 0.135) |

### What makes it read as modern

1. **Headlights:** thin, swept-back lamps that wrap into the fender. Their tops sit right on the hood line, about 0.8 m up. There is no upper grille, just a slot. A big trapezoidal lower grille fills most of the bumper.
2. **Windshield:** steeply raked (about 24°) with the cowl set far back, at about 1.25 m from the nose and behind the front-wheel centre. The roof peaks at the B-pillar.
3. **Beltline:** rises from about 0.96 m at the mirror to about 1.07 m at the C-pillar, with an upward kick in the rear side window and a thick C-pillar. The glass is shallow, about 0.40 m tall.
4. **Wheels:** large wheels in small gaps. The 0.32 m tyre radius is about 22% of the body height, with only 3–4 cm between tyre and arch. The rear overhang is short (0.80 m).
5. **Rear:** a roof spoiler over a fast hatch glass, plus horizontal LED taillights that wrap onto the side.

---

## 2. Midsize sedan: Toyota Camry (XV70, 2018–2023)

### Dimensions

| Item | Value | Src | Note |
|---|---|---|---|
| Overall length | 4.885 | S | Toyota UK spec. The US LE is 192.1 in (4.880 m). |
| Width without mirrors | 1.840 | S | |
| Height | 1.445 | S | US LE: 56.9 in (1.445 m). |
| Wheelbase | 2.825 | S | |
| Front / rear track | 1.590 / 1.615 (17 in); 1.580 / 1.605 (18 in) | S | |
| Ground clearance | 0.145 | S | |
| Front overhang | 0.975 | S | |
| Rear overhang | 1.085 | S | Check: 0.975 + 2.825 + 1.085 = 4.885. |
| Front / rear axle x | 0.975 / 3.800 | D | |
| Tyres | 215/55R17, 235/45R18 | S | |
| Tyre radius | **0.334** (both sizes) | D | |
| Windshield rake | **~26°** | P | |

### Side profile

The reference photo is a Japanese-market Camry G, which is the same body.

| Point | x | y | Src |
|---|---|---|---|
| Front bumper, most forward point (lower lip) | 0.00 | 0.28 | P (the face above slopes back about 5 cm) |
| Front bumper bottom | 0.14 | 0.18 | P |
| Front bumper top / grille top | 0.09 | 0.71 | P |
| Headlight top / top of nose | 0.20 | 0.74 | P |
| Hood front edge | 0.15 | 0.77 | P |
| Cowl (windshield base) | 1.43 | 0.97 | P |
| Windshield top (roof starts) | 2.27 | 1.38 | P |
| Roof highest point | 3.02 | 1.445 | S/P |
| Roof end (top of rear glass) | 3.49 | 1.42 | P |
| Rear window base | 4.45 | 1.09 | P |
| Trunk deck lip (spoiler edge) | 4.78 | 1.12 | P |
| Rear bumper top | 4.86 | 0.78 | P |
| Rear bumper, most rearward point | 4.885 | 0.61 | S/P |
| Rear bumper bottom | 4.78 | 0.29 | P |
| Beltline, front door (at mirror → rear edge) | 1.69 → 2.63 | 0.88 → 0.94 | P |
| Beltline, rear door | 3.42 | 0.99 | P |
| Beltline at C-pillar | 3.68 | 1.04 | P |
| Front door, front edge | 1.42 | – | P |
| B-pillar | 2.63 | – | P |
| Rear door, rear edge (mid-height) | 3.67 | – | P |
| Visible sill bottom | – | 0.24 | P (real clearance is 0.145) |

### What makes it read as modern

1. **Nose and hood:** a low, long hood with its front edge at about 0.77 m. The headlights are narrow and pulled back along the fender, about 0.20 m deep in side view.
2. **Roofline:** fastback-like. The peak is near the B-pillar. A very long rear glass, about 1 m in plan, runs down to a short deck of about 0.35 m with a lip spoiler. There is no upright three-box notch.
3. **Front bumper:** a big lower grille or intake with sharp, sculpted corners. The bumper face slopes back from the lower lip.
4. **Body side:** a strong crease running from headlight to taillight. The beltline climbs from 0.88 m to 1.04 m, and the side glass is shallow, about 0.45 m.
5. **Wheels:** 17–18 in rims with a 0.33 m tyre radius and tight arches. The rear overhang (1.085 m) is longer than the front (0.975 m).

---

## 3. Station wagon / estate: Volvo V60 (2nd gen, SPA, 2019–2022)

### Dimensions

| Item | Value | Src | Note |
|---|---|---|---|
| Overall length | 4.761 | 3P/S | carsales.com.au (T5 Inscription MY20). Volvo's support page gives the same figure. Later Volvo pages say 4.778. |
| Width without mirrors | 1.850 | 3P/S | |
| Height | 1.432 | 3P/S | Volvo lists 1.432–1.437 depending on the page. The photo suggests this includes the flush roof rails. |
| Wheelbase | 2.872 | 3P/S | |
| Front / rear track | 1.600 / 1.600 | 3P | Volvo gives 1.593–1.610 depending on wheel size. |
| Ground clearance | 0.147 | 3P | Volvo says 0.142. |
| Front overhang | 0.848 | 3P | |
| Rear overhang | 1.041 | 3P | Check: 0.848 + 2.872 + 1.041 = 4.761. |
| Front / rear axle x | 0.848 / 3.720 | D | |
| Tyres | 235/40R19 (T5 Inscription). 18 and 17 in sizes exist on other trims. | 3P | |
| Tyre radius | **0.335** (235/40R19); 0.334 (235/45R18) | D | |
| Windshield rake | **~25°** | P | |

### Side profile

| Point | x | y | Src |
|---|---|---|---|
| Front bumper, most forward point | 0.00 | 0.69 | P |
| Front bumper bottom | 0.05 | 0.21 | P |
| Front bumper top / grille top | 0.00 | 0.64 | P |
| Headlight top (front end → rear end of lamp) | 0.10 → 0.35 | 0.75 | P |
| Hood front edge | 0.03 | 0.79 | P |
| Cowl (windshield base) | 1.46 | 1.02 | P |
| Windshield top (roof starts) | 2.16 | 1.35 | P |
| Roof highest point (on the rails) | 2.81 | 1.43 | S/P |
| Roof end at rear (tailgate spoiler tip) | 4.43 | 1.32 | P |
| Tailgate glass base | 4.61 | 1.11 | P |
| Tailgate top | = spoiler tip | | P |
| Rear-most body above bumper (taillight) | 4.72 | 0.93 | P |
| Rear bumper top | 4.71 | 0.80 | P |
| Rear bumper, most rearward point | 4.761 | 0.60 | S/P |
| Rear bumper bottom | 4.68 | 0.28 | P |
| Beltline, front door (at mirror → rear edge) | 1.81 → 2.62 | 0.95 → 0.98 | P |
| Beltline, rear door | 3.31 | 1.02 | P |
| Beltline at quarter-glass base (D-pillar) | 4.17 | 1.09 | P |
| Front door, front edge | 1.48 | – | P |
| B-pillar | 2.62 | – | P |
| Rear door, rear edge (mid-height) | 3.57 | – | P |
| Visible sill bottom | – | 0.24 | P (real clearance is about 0.145) |

### What makes it read as modern

1. **Roof:** long and nearly flat, with flush rails. It drops only about 0.1 m by the tailgate spoiler at x 4.43. The D-pillar leans forward and the tailgate glass is raked, so it is not a vertical box.
2. **Glasshouse:** a chrome window surround. The beltline rises toward the back and ends in a tapering quarter window.
3. **Nose:** a long dash-to-axle distance (cowl at 1.46 m, front axle at 0.85 m) with a low, short front. Thin LED headlights with a T-shaped daytime running-light signature, and a flat, upright grille.
4. **Stance:** low (0.15 m clearance) on 18–19 in wheels with a 0.335 m tyre radius. The arches are tight and the body sides are flat.
5. **Rear lights:** tall vertical taillights that run up the D-pillar beside the tailgate.

---

## 4. Full-size pickup, crew cab, short bed: Ford F-150 SuperCrew, 5.5 ft box (14th gen, 2021–2023)

### Dimensions

| Item | Value | Src | Note |
|---|---|---|---|
| Overall length | 5.885 (231.7 in) | S | |
| Width without mirrors | 2.029 (79.9 in) | S | |
| Height (cab) | 1.961 (77.2 in) 4x4; 1.920 (75.6 in) 4x2 | S | |
| Wheelbase | 3.693 (145.4 in) | S | |
| Front / rear track | 1.725 / 1.735 (67.9 / 68.3 in) | S | |
| Ground clearance | 0.239 (9.4 in) 4x4; 0.216 (8.5 in) 4x2 | S | |
| Front overhang | 0.955 (37.6 in) | S | |
| Rear overhang | 1.234 (48.6 in) | S | Check: 37.6 + 145.4 + 48.6 = 231.6 in. |
| Front / rear axle x | 0.955 / 4.648 | D | |
| Approach / departure angle | 24.3° / 25.3° (4x4); 21.8° / 22.9° (4x2) | S | |
| Front bumper to back of cab | **3.957** (155.8 in) | S | |
| Bed inside length, floor / top | 1.704 / 1.661 (67.1 / 65.4 in) | S | The floor figure is from Ford's 2021 tech specs; the top figure is from the dimensions guide on f150forum.com. |
| Bed inside depth | 0.544 (21.4 in) | S | |
| Width between wheelhouses | 1.285 (50.6 in) | S | |
| Open tailgate height above ground (≈ bed floor) | 0.886 (34.9 in) 4x4; 0.836 (32.9 in) 4x2 | S | |
| Bed rail height | **≈1.43** 4x4; ≈1.38 4x2 | D | Bed floor + depth (0.886 + 0.544). The photo reads 1.37–1.43. |
| Tyres | 245/70R17 (std), 265/70R17, 275/65R18, 275/60R20, 275/50R22 | S | |
| Tyre radius | **0.407** (275/65R18), 0.419 (275/60R20), 0.387 (245/70R17) | D | |
| Windshield rake | **~47°** | P | |

### Side profile

The reference photo is a 2021 F-150 XLT SuperCrew, 5.5 ft box.

| Point | x | y | Src |
|---|---|---|---|
| Front bumper, most forward point | 0.00 | 0.60 | P (the bumper face runs from about 0.35 to 0.68) |
| Front bumper bottom (air dam) | 0.10 | 0.33 | E (from the 24° approach angle and 0.955 m overhang; the photo reads lower because of shadow) |
| Front bumper top | 0.03 | 0.66 | P |
| Headlight top | 0.05 | 1.17 | P |
| Hood front edge (top of nose) | 0.08 | 1.24 | P (±0.05; the two fits gave 1.19 and 1.29) |
| Cowl (windshield base) | 1.55 | 1.43 | P |
| Windshield top (roof starts) | 2.00 | 1.92 | P |
| Roof highest point | ~3.0 | 1.96 | S/P |
| Roof end at cab back | 3.70 | 1.91 | P |
| Cab back | **3.96** | – | S (the photo reads 3.90–3.95) |
| Bed front wall | 3.98 | – | P |
| Bed rail top (front → rear) | 3.98 → 5.78 | 1.42 | D/P |
| Tailgate top, rear edge | 5.78 | 1.42 | P |
| Bed floor | – | 0.886 | S |
| Rear bumper top (step) | 5.85 | 0.76 | P/E (the photo reads 0.72–0.74; the bed floor is about 0.1 higher) |
| Rear bumper, most rearward point | 5.885 | 0.63 | S/P |
| Rear bumper bottom | 5.80 | 0.47 | P |
| Beltline, front door: low "dip" by the mirror → step up | 2.10 → 2.40 | 1.27 → 1.37 | P |
| Beltline, front door rear edge | 2.85 | 1.38 | P |
| Beltline, rear door | 3.65 | 1.38 | P |
| Front door, front edge | 1.58 | – | P |
| B-pillar | 2.85 | – | P |
| Rear door, rear edge | 3.88 | – | P |
| Running board bottom | – | 0.27 | P |

The bed outer length (cab-back gap to tailgate) is about 1.82 m (P); the inside floor is 1.704 m (S).

### What makes it read as modern

1. **Front face:** tall and flat, with the hood front edge at about 1.24 m, roughly 63% of the cab height. A big grille fills the face between the headlights. The headlights are C-shaped or LED and cut into the grille.
2. **Front bumper:** integrated with the body (body-colour or chrome) and has a lower air dam. The front overhang is short (0.955 m) and the hood is long; the cowl sits at 1.55 m.
3. **Beltline:** high, at about 1.38 m. A stepped dip in the front door window near the mirror is a strong 2015+ F-150 cue. The bed rail sits flush with the beltline, at about 1.42 m.
4. **Wheels and arches:** 18–20 in wheels with a 0.41–0.42 m tyre radius, which reads big against the 1.96 m body. The arch flares are square-cornered, and there are running boards.
5. **Rear:** a tailgate with a small integrated spoiler lip, tall vertical taillights, and a step bumper about 0.1 m below the bed floor.

---

## 5. Full-size cargo van, high roof: Ford Transit 148 in WB, high roof (2020–2023)

The main dimensions below are for the regular-length 148 in high roof. The figures barely changed between the 2015 and 2026 spec sheets; I used the 2026 Ford sheet where they differ. The 148 in extended-length (EL) high roof is listed separately because the reference photo is an EL with dual rear wheels.

### Dimensions

| Item | 148 HR regular | 148 HR EL | Src |
|---|---|---|---|
| Overall length | **5.982** (235.5 in) | 6.703 (263.9 in) | S |
| Width without mirrors | 2.065 (81.3 in) | 2.065 SRW / 2.126 DRW | S |
| Height | **2.784** (109.6 in) | 2.804 (110.4 in) | S |
| Wheelbase | 3.749 (147.6 in) | 3.749 | S |
| Front / rear track | 1.732 / 1.742 (68.2 / 68.6 in) | DRW rear 1.669 | S |
| Front overhang | **1.024** (40.3 in) | 1.024 | S |
| Rear overhang | **1.209** (47.6 in) | 1.930 (76.0 in) | S. Regular check: 40.3 + 147.6 + 47.6 = 235.5 in. |
| Front / rear axle x | 1.024 / 4.773 | 1.024 / 4.773 | D |
| Load floor height (curb) | 0.729 (28.7 in) | 0.711 (28.0 in) | S |
| Cargo floor length / max cargo height | 3.650 / 2.070 | 4.374 / 2.070 | S |
| Rear door opening height | 1.887 (74.3 in) | 1.887 | S |
| Ground clearance (minimum running) | ≈0.152 (6.0 in) | | S (from the 2015 Ford table for the Transit wagon; Ford doesn't publish a van figure) |
| Tyres | 235/65R16C | DRW: 195/75R16C | S (2015 Ford source book) |
| Tyre radius | **0.356** | 0.349 | D |
| Windshield rake | **~43°** | | P |

### Side profile

The cab and front come from the photo of an EL with dual rear wheels; the cab and front are the same as the regular-length van. The rear is placed from the regular-length specs, using the corner shape seen in the photo.

| Point | x | y | Src |
|---|---|---|---|
| Front bumper, most forward point | 0.00 | 0.66 | P |
| Front bumper bottom | 0.08 | 0.33 | P |
| Front bumper top | 0.05 | 0.81 | P |
| Headlight top | 0.18 | 1.15 | P |
| Hood front edge (top of nose) | 0.07 | 1.23 | P |
| Cowl (windshield base) | 0.84 | 1.41 | P |
| Windshield top (high-roof cap starts) | 1.65 | 2.17 | P |
| Roof reaches full height | 2.70 | 2.78 | P |
| Roof highest point (flat from 2.7 to 5.7) | ~3–5 | 2.784 | S |
| Roof end at rear (rounding starts) | 5.69 | 2.78 | P (scaled from the EL) |
| Rear top corner (rear face turns vertical) | 5.87 | 2.58 | P |
| Rear face (barn doors) | 5.98 | 2.55 → 0.80 | S/P |
| Rear bumper top | 5.98 | 0.73 | P (the load floor is 0.729, S) |
| Rear bumper bottom | 5.95 | 0.39 | P |
| Beltline, front door (front → rear, rising) | 1.15 → 2.10 | 1.19 → 1.36 | P |
| Front door, front edge | 1.15 | – | P |
| B-pillar (front door rear edge) | 2.30 | – | P |
| Sliding side door, rear edge | 3.78 | – | P (opening width is 1.30 m, S) |
| Rocker bottom | – | 0.24 | P |
| EL only: roof end / rear face | 6.41 / 6.70 | 2.80 | P/S |

### What makes it read as modern

1. **Nose:** short and car-like, sloping from a hood front edge at about 1.23 m to the cowl at 0.84 m. Headlights sweep back and up into the fender, and a large trapezoidal grille sits low. The front is not a flat brick.
2. **Windshield and roof:** a big windshield raked at about 43°. Above it, a separate high-roof cap swoops from 2.17 m up to 2.78 m over about 1 m, then runs flat to a rounded rear corner.
3. **Wheels:** small 16 in wheels, with a tyre radius of only 0.356 against 2.78 m of body. The body sides are slab-flat, with a visible sliding-door track and a black lower rub strip.
4. **Cladding:** unpainted black bumpers and lower cladding at both ends, plus black mirror housings.
5. **Rear:** tall vertical taillights in the rear pillars and tall barn doors (1.89 m opening).

---

## 6. Box truck / moving truck, 15 ft: U-Haul 15 ft on a Ford E-350/E-450 cutaway, 158 in WB

U-Haul doesn't publish the chassis or the overall size. The photographed 15 ft truck (fleet code "DC", marked "UNDER 14,500 GROSS") fits the Ford E-Series cutaway on the 158 in wheelbase well. With that calibration, the front bumper and cab back land within 7 cm of Ford's figures. A 176 in wheelbase put the cab back 0.25 m off.

U-Haul's "15 ft" is the inside length at the roofline, so it includes Mom's Attic. A 17 ft U-Haul listing shows the same pattern: a 201.25 in roofline against a 170.75 in floor, a 30.5 in (2'6") difference. So the 15 ft box floor is about 12'6" (3.81 m). That matches the photo's 3.76 m outer box.

### Dimensions

| Item | Value | Src | Note |
|---|---|---|---|
| Chassis overall length (frame end) | 6.632 (261.1 in) | S | Ford E-Series cutaway, 158 in WB. |
| Box truck overall length (to rear step) | ≈6.35–6.40 | P | The photo's box ends 0.35 m short of the frame end; upfitters trim frames. |
| Wheelbase | 4.013 (158.0 in) | S | |
| Front overhang | **0.879** (34.6 in) | S | |
| Chassis rear overhang (axle to frame end) | 1.740 (68.5 in) | S | |
| Box rear overhang (axle to box rear) | ≈1.39 | P | Box rear 6.28 − rear axle 4.892. |
| Front / rear axle x | 0.879 / 4.892 | D | |
| Cab length (bumper to back of cab) | **2.350** (92.5 in) | S | |
| Cab back to rear axle | 2.540 (100.0 in) | S | |
| Cab height (curb) | **2.040** (80.3 in) | S | |
| Top of frame (loaded) | ≈0.66 (25.9–26.2 in) | S | Load height loaded. Frame top to cab top is 58.4 in. |
| Front / rear track | 1.763 (69.4 in) / 1.831–1.915 (72.1 / 75.4 in, dual rear) | S | |
| Ground clearance | ≈0.18 (7.0 in, rear axle loaded) | S | Ford gives this for the stripped chassis; it isn't listed for the cutaway. |
| Tyres | LT225/75R16E (dual rear); LT245/75R16E (single rear) | S | |
| Tyre radius | **0.372** (LT225/75R16); 0.387 (LT245/75R16) | D | |
| Box inside L × W × H | 4.57 (roofline incl. attic) × 2.34 × 2.18 (15' × 7'8" × 7'2") | S | U-Haul |
| Mom's Attic inside L × W × H | 0.76 × 2.34 × 0.79 (2'6" × 7'8" × 2'7") | S | U-Haul |
| Box floor (deck) height | **0.838** (33 in) | S | U-Haul |
| Rear door opening W × H | 2.21 × 1.96 (7'3" × 6'5") | S | U-Haul |
| Box floor length | ≈3.81 (12'6") | D | 15' − 2'6" attic. |
| Box outer length (front wall → rear wall) | **≈3.83** | P/D | |
| Box outer width | ≈2.43 (95.5 in) | 3P | From the 17 ft U-Haul listing; same body family. |
| Box top height | **≈3.05** | P/3P | The photo reads 3.11. The 17 ft listing gives 119 in (3.02) top to ground. U-Haul quotes 11 ft as clearance. |
| How far the box hangs over the cab | ≈0.58 at the top, ≈1.04 at the raked nose's lowest front point | P | |
| Windshield rake | **~63°** | P | |

### Side profile

| Point | x | y | Src |
|---|---|---|---|
| Front bumper, most forward point | 0.00 | 0.45 | P (the bumper face runs from about 0.25 to 0.61) |
| Front bumper bottom | 0.05 | 0.25 | P |
| Front bumper top | 0.03 | 0.61 | P |
| Headlight top | 0.13 | 1.02 | P |
| Hood front edge (top of nose) | 0.09 | 1.13 | P |
| Cowl (windshield base) | 1.27 | 1.40 | P |
| Windshield top (cab roof starts) | 1.54 | 1.93 | P |
| Cab roof highest point | 2.00 | 2.04 | S |
| Cab back | **2.35** | – | S (the photo reads 2.42) |
| Attic nose, lowest front point (raked face) | 1.41 | 1.98 | P |
| Attic nose, top front corner | 1.87 | 3.05 | P |
| Attic underside (above the cab roof) | 1.6 → 2.45 | 2.28 | P |
| Box front wall (below the attic) | 2.45 | – | P |
| Box top (flat, rounded corners) | 1.9 → 6.25 | 3.05 | P/3P |
| Box rear wall | 6.28 | 3.05 → 0.45 | P |
| Box floor (deck) | 2.45 → 6.28 | 0.838 | S |
| Box body bottom (sills / side skirt) | 2.5 → 6.28 | ≈0.40 | P (0.37–0.45) |
| Rear step / ramp-tray bottom | 6.35 | 0.35 | P |
| Beltline, cab door (front → rear) | 1.48 → 2.19 | 1.31 → 1.35 | P |
| Cab door, front edge | 1.23 | – | P |
| Cab door, rear edge | 2.29 | – | P |
| Cab length | 2.35 | | S |
| Box length (outer) | 3.83 | | P/D |
| Box height (top) | 3.05 | | P |
| Box floor height | 0.838 | | S |
| Box overhang over the cab | 0.58–1.04 | | P |

### What makes it read as modern

1. **Cab:** a separate cutaway van cab with a long hood (about 1.3 m from bumper to cowl) and a near-upright windshield. The 2015+ cab has large swept headlight clusters and a big grille with three horizontal bars.
2. **Box size:** the box is clearly bigger than the cab. It is about 1 m taller (3.05 vs 2.04 m) and about 0.4 m wider (2.43 vs about 2.0 m), so its front corner sticks out past the cab's sides.
3. **Mom's Attic:** a raked, aerodynamic nose. Its front face leans back like a windshield, from x 1.41 at the bottom to 1.87 at the top, and its underside sits about 0.24 m above the cab roof.
4. **Box construction:** flat sides with rounded aluminium corner caps, rub rails along the floor line, and full-length side skirts down to about 0.4 m.
5. **Wheels and rear:** dual rear wheels on 16 in steel rims. A low deck (0.84 m) with a pull-out ramp tray under the floor, and a rear step bumper.

---

## Reference images

The photos are saved in `/spare/cg-cars-work/ref/`. Each `*_side_points.jpg` is the same photo with the measured points marked. Yellow circles are numbered in the order of the point lists used for the tables. Magenta vertical lines are the door cuts and the cab and box walls.

| File | Subject | Commons page | Licence / author |
|---|---|---|---|
| `hatchback_side.jpg`, `hatchback_side_points.jpg` | Toyota Corolla Sport hybrid (E210) | https://commons.wikimedia.org/wiki/File:Toyota_COROLLA_SPORT_HYBRID_G%22Z%222WD_(6AA-ZWE211H-BHXNB-Z)_left.jpg | CC BY-SA 4.0, Tokumeigakarinoaoshima |
| `sedan_side.jpg`, `sedan_side_points.jpg` | Toyota Camry G (XV70) | https://commons.wikimedia.org/wiki/File:Toyota_CAMRY_G%22Leather_Package%22_(DAA-AXVH70-AEXNB)_left.jpg | CC BY-SA 4.0, Tokumeigakarinoaoshima |
| `wagon_side.jpg`, `wagon_side_points.jpg` | Volvo V60 D4 (2nd gen) | https://commons.wikimedia.org/wiki/File:Black_Volvo_V60_D4_side_view.jpg | CC BY 4.0, Renée Kools |
| `pickup_side.jpg`, `pickup_side_points.jpg` | 2021 Ford F-150 XLT SuperCrew 5.5 ft | https://commons.wikimedia.org/wiki/File:Ford_F-150_V6_XLT_2021_(54198898468).jpg | CC BY-SA 2.0, RL GNZLZ |
| `van_side.jpg`, `van_side_points.jpg` | Ford Transit high roof (148 in EL, dual rear wheels) | https://commons.wikimedia.org/wiki/File:Ford_Transit_Loomis.jpg | Public domain, Bull-Doser |
| `boxtruck_side.jpg`, `boxtruck_side_points.jpg` | U-Haul 15 ft (Ford E-Series cutaway) | https://commons.wikimedia.org/wiki/File:Laughlin_moving_6697549.jpg | Public domain (US Air Force photo) |

All the photos show brand logos and liveries. Use them for proportions only; keep the models unbranded.

## Sources

### Hatchback

- Toyota UK, Corolla press pack, January 2022. Hatchback and Touring Sports dimensions, track, overhangs, clearance and tyres: https://media.toyota.co.uk/wp-content/uploads/sites/5/pdf/220123M-Corolla-Press-Pack.pdf
- US 2022 Corolla Hatchback brochure. The 172.0 in length and other US figures come from the search-result summary; I didn't open the brochure: https://www.toyota.com/content/dam/toyota/brochures/pdf/2022/corollahatchback_ebrochure.pdf
- Golf Mk8 comparison figures: https://www.auto-data.net/en/volkswagen-golf-viii-1.5-tsi-130hp-38151 and https://en.wikipedia.org/wiki/Volkswagen_Golf_Mk8

### Sedan

- Toyota UK, Camry Hybrid technical specifications, March 2021. Length, width, height, wheelbase, track by wheel size, overhangs, clearance and tyres: https://media.toyota.co.uk/wp-content/uploads/sites/5/2021/03/1614162882210222MCamryTechSpec.pdf
- US 2022 Camry figures (192.1 in length, 56.9 in height, 5.7 in clearance): https://www.thecarconnection.com/specifications/toyota_camry_2022

### Wagon

- carsales.com.au, 2019 Volvo V60 T5 Inscription (MY20). Length, width, height, wheelbase, track, overhangs, clearance and tyres: https://www.carsales.com.au/research/volvo/v60/2019/t5-inscription/
- Volvo V60 support page with dimensions. It blocks automated fetches; its figures (2872 wheelbase, 4761 length, 1850 width, 1437 height, 142 clearance, 1593–1610 track) come from the search index: https://www.volvocars.com/lb/support/car/v60/20w17/article/766ee075f0e03896c0a8015109ee0749/

### Pickup

- Ford, 2021 F-150 technical specs (PDF). The SuperCrew 145.4 in table: overhangs, tracks, angles, clearance, tailgate height, front bumper to back of cab, box dimensions and tyres: https://www.fromtheroad.ford.com/content/dam/fordmediasite/us/en/library/2021/specs/2021-F-150-Technical-Specs.pdf

### Van

- Ford, 2026 Transit specs (PDF). Cargo van exterior and cargo dimensions by roof and length: https://www.fromtheroad.ford.com/content/dam/fordmediasite/us/en/library/2026/specs/2026_Ford_Transit_Specs.pdf
- Ford 2015 Transit dimensions and capacities (a copy of the Ford source book pages). Track, tyres, wagon running ground clearance and the van table: https://faroutride.com/wp-content/uploads/2016/02/2015-Transit-dimensions-and-capacities.pdf

### Box truck

- Ford, 2024 E-Series cutaway and stripped chassis specs (dealer source-book print). Cab length, cab-to-axle, overhangs, wheelbase, overall length, cab height, tracks and tyres: https://madocumentupload.marketingassociates.com/api/Document/GetFile?v1=7579106&v2=110922085035&v3=60&v4=edc71098bf9631c5e4de11aa1e891618dfd34cc519d232e33cfa1a6f&v5=False
- U-Haul, 15 ft truck specs. Inside dimensions, Mom's Attic, deck height, door opening, clearance and GVW: https://www.uhaul.com/Tips/Loading/How-To-Load-A-15-Foot-U-Haul-Truck-36519/
- U-Haul Truck Sales listing for a 17 ft Ford E350 (176 in WB). Roofline and floor inside length, box outside height and width, top-to-ground height: https://trucksales.uhaul.com/Vehicles/PrintDetails?postal=44035&storeID=766029&equipmentNumber=EL2420G&searchString=%7E%2FHome%2FSearchResults%3Faddress%3D44035

## Gaps and caveats

- **Golf overhangs:** VW publishes no front/rear overhang lengths for the Golf Mk8, only angles. That is why the hatchback is a Corolla.
- **V60 dimensions:** the overhang split and the 147 mm clearance are third-party figures (carsales). I couldn't fetch Volvo's own page.
- **Transit ground clearance:** Ford doesn't publish one for the cargo van. The 0.152 m figure is the minimum running clearance from the 2015 Transit wagon table.
- **Transit photo:** I couldn't find a clean regular-length photo, so the van's rear-end shape is scaled from the extended-length (EL) dual-rear-wheel photo.
- **Box truck chassis:** U-Haul doesn't state the 15 ft truck's chassis, wheelbase, overall length or outside box size. The 158 in WB comes from fitting the photo. The box outer length, box height and attic overhang are photo estimates checked against U-Haul's inside dimensions and a 17 ft U-Haul listing. The photographed truck's box ends about 0.35 m short of Ford's frame end; treat the overall length as about 6.35–6.4 m.
- **Photo heights near the ground:** these come out high because the cameras were at about waist height. Use the spec ground clearance, not the photo, for the underbody line.
- **Windshield rake:** taken from the side-view A-pillar line, cowl to roof. The glass's true installed angle differs slightly.
