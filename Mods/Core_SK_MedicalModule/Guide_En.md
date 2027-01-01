# Core SK - Medical Module — Player reference
[Русский](Ru.md) · RimWorld 1.7 · `hsk.module.medical`

[Jobs](#jobs) · [Treatment](#care) · [Courses](#courses) · [Surgery](#surgery) · [Hospital](#ward) · [Biosculpter](#biosculpter) · [Vaccines](#vaccines) · [Genes](#genes) · [Chronic diseases](#chronic) · [Production](#craft) · [Outbreaks](#events) · [Settings](#settings)

A day lasts 24 in-game hours. A year lasts 60 days. Treatment times assume default settings. Monospace names are searchable def IDs.

<a id="jobs"></a>
## 1. Jobs

| Job | Tasks | Skill |
|---|---|---|
| Surgeon `Surgeon` | Rescue, tending humans and animals, self-tending, surgery | Medical |
| Medic `Doctor` | Make drugs, stimulants and vaccines. Extract bioferrite with Anomaly | Medical for production |
| Orderly `Orderly` | Feed and visit patients, provide hemogen, hygiene and other care | No Medical requirement |

One pawn can do all three jobs. For a stalled medicine bill, check the Medic priority, skill, bench access and ingredient filter.

<a id="care"></a>
## 2. Treatment selection

Potency affects tend quality. The cap limits the final quality of one tend. Neither stat is a survival or surgery success chance.

| Supply | Potency | Cap |
|---|---:|---:|
| Herbal medicine `MedicineHerbal` | 30% | 60% |
| Bandage `Bandagekit` | 40% | 50% |
| Sanitary kit `SanitaryKit` | 50% | 60% |
| Apothecary kit `ApothecaryKit` | 60% | 70% |
| Basic medicine kit `Herbmedicine` | 70% | 80% |
| Antiseptic bandage `MSASBandage` | 70% | 80% |
| Nanobandage `MSNanoBandage` | 90% | 90% |
| Industrial medicine `MedicineIndustrial` | 100% | 100% |
| Advanced medicine (glitterworld medicine) `MedicineUltratech` | 130% | 130% |

**Realistic bandages are enabled by default.** Use bandages for external injuries and eligible sprains. Infections and internal injuries require other supplies. Ordinary bandages cannot be used in surgery. Antiseptic and nanobandages are eligible only for tooth extraction, minor and intermediate necrosis excision, body part removal, peg legs and hook hands. The operation’s own requirements still apply.

### Infections

Hours show the base duration of one tend. Check the Health timer. For diseases with an immunity bar, provide rest and repeat tending until immunity is complete. Medication can supplement tending.

| Condition | Hours | Actions |
|---|---:|---|
| Wound infection | 18 | Early antibiotic `MedicalDrink` for one day or stronger spectracillin. Watch for sepsis and necrosis |
| Inflammation | 24 | Tend promptly, monitor for sepsis |
| Plague, sepsis | 36 | Start spectracillin early. Immunity can clear plague without it |
| Pneumonia, cholera | 12 | Spectracillin |
| Dysentery, lung rot | 48 | Spectracillin |
| Strep throat | 24 | Accumulate 300% tend quality or maintain spectracillin for about two days |
| Ear infection | 40 | Tend and give spectracillin |
| Tuberculosis | 120 | Spectracillin. Check for encapsulated tuberculosis after recovery |
| Flu / malaria / sleeping sickness | 48 / 72 / 120 | Rest and tending. Spectracillin has no effect |
| Measles, Ebola | 12 | Rest and tending |
| Coronavirus | 6 | Watch for secondary pneumonia and treat it separately |
| Hepatitis K | 120 | Regular tending controls progression. No immunity gain during illness |

<a id="courses"></a>
## 3. Drugs and courses

Courses count time under active treatment. Accumulated courses lose 6 hours of progress per untreated day. Dose counts assume uninterrupted full-strength treatment starting from zero.

| Drug | Dose duration | Diagnosis | Course | Doses |
|---|---:|---|---:|---:|
| Spectracillin `MSRimoxicillin` | 2 d | Active or encapsulated tuberculosis | 18 d | 9 |
| Spectracillin | 2 d | Hansen–Kampff disease `HansenKampffDisease` | 14 d | 7 |
| Helminthol `MSRimtarol` | 3 d | Worms and muscle parasites | 4 d | 2 |
| Antinites `MSAntinites` | 3 d | Fibrous / sensory mechanites | 5 d | 2 |
| Antinites | 3 d | Lymphatic mechanites | 8 d | 3 |
| Vinacol `MSVinacol` | 4 d | Benign growth / carcinoma / blood cancer | 6 / 10 / 14 d | 2 / 3 / 4 |
| Timorex `MSRimzac` | 4 d | PTSD | 20 d | 5 |

- **Without helminthol.** Tend every 48 h. Gut and lung worms need 400% total tend quality. Brain worms, heartworms and muscle parasites need 500%. At 50% per tend this takes 8 or 10 tends. Treat scars separately.
- **Persistent distress `Unease`.** Maintain timorex for about 12 days per stage. Clarity provides temporary relief in severe cases and causes drowsiness.
- **Addictions.** One scrubnites injection treats all chemical addictions present at injection, including luciferium. Genetic drug dependencies remain. Days required = 3 + 2 × (addiction count − 1).

| Condition | Treatment and limits |
|---|---|
| Food poisoning | 1 activated charcoal tablet. Recovery ×3 for 12 h. Repeat doses refresh duration |
| Toxic buildup | Remove exposure. Antitox lowers toxin levels over 2 days |
| Fresh wounds | Apply antiseptic cream before tending. Reduces infection risk in tended wounds for one day |
| Burns | Panthenol for 2 days. Healing burns only |
| Asthma / respiratory symptoms | Antihistamine inhaler for asthma for 1 day. Firethroat for respiratory symptoms for 2 days |
| Pain, migraine | Ibuprofen, codamol or morphine. Only the strongest analgesic acts. Migraine lasts 2–4 days and can end sooner with tending |
| Multiple sclerosis | Myelostat stops progression for 12 days. Existing damage remains |
| Acne | Ages 13–19. Apply skin care for 15 days after onset |

<a id="surgery"></a>
## 4. Surgery

Health → Operations → Add bill. For a missing operation check research, body part and injury type. For a stalled bill check the surgeon, medical bed, allowed care level and accessible ingredients.

| Condition | Procedure |
|---|---|
| Necrosis after sepsis, burns or infection | Excision depends on the affected part. `ExciseNecrosisMinor` / `ExciseNecrosisLimb` / `ExciseNecrosis` |
| Organ scarring | Treat tissue scarring `RepairOrganScarring`. For brain scars select permanent brain injury repair |
| Pneumothorax | Drain `DrainPneumothorax`. Tending slows deterioration |
| Blocked artery / cerebral artery stenosis | Arterial / cerebral stent `MSArterialStent` / `MSCerebralStentDO` |
| Appendicitis / toothache | Remove appendix `Appendicectomy` / extract tooth `ExtractTooth` |
| Carcinoma | Excise `ExciseCarcinoma` or complete a vinacol course |
| Asthma / dementia / Alzheimer’s | `CureChronicAsthma` / `CureChronicDementia` / `CureChronicAlzheimers` |
| Abasia | Wait for recovery or perform `CureAbasia`. Spontaneous early recovery is possible |

### DLC surgery and implants

| Operation | Requirements |
|---|---|
| Implant a xenogerm (Biotech) | Clinic III `HospitalBed`, Medicine 8, 4 units of medicine. Making xenogerms requires xenogenetics. The sanguophage’s gene reimplantation ability bypasses this operation |
| Install revenant vertebrae (Anomaly) | Implantation VIII `Prosthesis_install_D4` |
| Install or remove a pilot assistant (Odyssey) | Implantation VIII. Craft at the bionics workbench after researching advanced gravtech |
| Install or remove a vacskin gland (Odyssey + Royalty) | Implantation VIII. Craft at the bionics workbench after researching skin glands |

A **detoxifier stomach** `DetoxifierStomach` (Royalty) protects against gut worms. With Dubs Bad Hygiene it also prevents cholera and dysentery. Protection lasts while the implant is installed.

<a id="ward"></a>
## 5. Hospital and infusion pumps

Base stats before material, quality and facility modifiers. Tend bonus is in percentage points. Surgery is a success chance multiplier.

| Bed | Clinic | Rest | Comfort | Immunity | Tend | Surgery |
|---|---|---:|---:|---:|---:|---:|
| Primitive mat | I | 70% | 40% | 104% | +3 | 90% |
| Standard mat | II | 75% | 50% | 107% | +6 | 95% |
| Hospital bed | III | 90% | 75% | 120% | +10 | 110% |
| Advanced mat | VI | 78% | 60% | 112% | +8 | 100% |
| Advanced hospital bed | VI | 95% | 80% | 125% | +13 | 115% |
| Ultra mat | VIII | 80% | 65% | 116% | +9 | 105% |

Make the primitive mat at a crafting spot and the others at a hand or electric tailoring bench. Research gates crafting. Mats can be reinstalled and carried in caravans. They support monitors, surgical tools and lamps.

**Infusion pump.** Link medical beds, select a mode and provide supplies. One pump treats up to two patients in one mode. Use separate pumps for concurrent therapies. Electric pumps draw 500 W at full power, use 20% fewer supplies and stop without power.

| Mode | Supply | Trigger / effect |
|---|---|---|
| Bleeding | Hemogen pack | Reduces bleeding by 75%. Use a separate transfusion to replace lost blood |
| Nutrition | Raw food | Replenishes food and, if applicable, hydration |
| Pain relief | Ibuprofen | Requires pain and no stronger active analgesic |
| Antibiotics | Spectracillin | Requires an eligible diagnosis. Shares the tablet effect |
| Sedation | Neutroamine | Maintains sedation |

Each mode retains its own stock. Capacity is 5 units, or 150 units of 0.05 nutrition each for feeding. Refill target is 80%. Baseline blood recovery is 25 percentage points per day.

<a id="biosculpter"></a>
### Biosculpter pod (Ideology)

Research biosculpting `Biosculpting`. The table lists base durations. Select the pod to check the actual cycle time.

| Cycle | Days | Result on completion |
|---|---:|---|
| Medic | 6 | Heals fresh wounds, clears blood loss and cures **one random** condition from the medic list |
| Bioregeneration | 25 | Requires bioregeneration research and 2 glitterworld medicine `MedicineUltratech`. Heals fresh wounds, clears blood loss, regrows eligible missing parts and cures **one random** eligible condition or permanent injury |
| Age reversal | 8 | At the default aging rate, reduces biological age by one year down to the minimum adult age. Any actual age reduction removes frailty `Frail`. This also applies to chronophagy in Anomaly |

**Medic list** (25 conditions with Dubs Bad Hygiene, 23 without)

- Flu, common cold, strep throat, ear infection, measles, coronavirus, Ebola and pneumonia.
- Plague, wound infection, sepsis, scaria infection, hepatitis K, Hansen–Kampff disease, active and latent tuberculosis. Dubs Bad Hygiene adds cholera and dysentery.
- Malaria, sleeping sickness, muscle parasites, gut worms, brain worms, heartworms and lung worms.

**Bioregeneration list** (15 conditions plus permanent injuries)

- Asthma, bad back, cataracts, blindness, frailty, hearing loss and heart artery blockage.
- Multiple sclerosis, Parkinson’s disease, osteoporosis, cerebral artery stenosis, cirrhosis, benign growth, stomach ulcer and organ scarring.
- Eligible missing parts include eyes, ears, nose, tongue, fingers and toes. Artificial parts stay in place. Eyes do not regrow if the pawn’s ideoligion approves of blindness.

A pawn with cirrhosis and an old scar may lose only the scar. Check the possible outcomes before starting the cycle. The medic cycle does not clear induced coma, anesthesia or recovery from brain surgery. Treat mechanites with [antinites](#courses).

<a id="vaccines"></a>
## 6. Vaccines and immune memory

Vaccines permanently reduce the risk of a new infection. The strongest overlapping protection applies. Vaccination does not clear active or latent infections.

| Vaccine | Protection | Targets |
|---|---:|---|
| Common viral | 80% | Human and animal flu, common cold, coronavirus |
| Severe viral | 75% | Measles, hepatitis K, Ebola |
| Acute bacterial | 75% | Human and animal plague, pneumonia, strep throat, ear infection, dysentery, cholera, lung rot, blood rot, scaria |
| Chronic bacterial | 85% | Tuberculosis, Hansen–Kampff disease |
| Protozoal | 80% | Malaria, sleeping sickness |
| Universal archite | 98% | All groups above plus wound infection, sepsis, worms, muscle parasites, mechanites, benign growths, carcinoma and blood cancer |

After recovery, temporary protection starts at 100% and falls linearly to vaccine protection or zero. Days below show full protection + fading.

| Days | Conditions |
|---|---|
| 4 + 4 | Common cold, ear infection |
| 6 + 6 | Strep throat, pneumonia, dysentery, lung rot |
| 10 + 10 | Flu, plague, coronavirus, cholera, blood rot, scaria |
| 11.25 + 11.25 | Hansen–Kampff disease |
| 12 + 12 | Malaria, sleeping sickness |
| 18 + 18 | Measles, hepatitis K, Ebola, tuberculosis |

<a id="genes"></a>
### Genes (Biotech)

| Active gene | Effect |
|---|---|
| Perfect immunity `PerfectImmunity` | Blocks new cases of the conditions listed below, including contact transmission. No time limit |
| Super immunity `Immunity_SuperStrong` | Immunity gain speed ×1.5. Infection is still possible |
| Non-senescent `DiseaseFree` | Blocks the conditions listed below when the game rolls for disease or complications. Existing diagnoses remain |
| Scarless `TotalHealing` | Every 15–30 days, cures one random permanent injury or chronic illness if an eligible target exists. Also prevents new organ scars `OrganScarring` from complications |

**Perfect immunity** covers the entire [medic list](#biosculpter) except scaria infection. It also blocks fever `Fever`, lung rot and organ decay. Blood rot and mechanites remain possible.

**Non-senescent** protects against carcinoma, heart attack, bad back, frailty, cataracts, dementia, Alzheimer’s disease, asthma, heart artery blockage, hearing loss, stroke, stomach ulcers and the conditions marked below. Cirrhosis can still develop, including from alcohol use.

<a id="chronic"></a>
### Chronic diseases

The module marks seven additional conditions as `chronic`. Scarless can heal any of the seven. In Anomaly they also qualify for removal when a mutant type clears chronic illnesses.

| Condition | Prevented by non-senescent | Eligible for bioregeneration | Other option |
|---|:---:|:---:|---|
| Multiple sclerosis | Yes | Yes | Myelostat pauses progression for 12 days |
| Parkinson’s disease | Yes | Yes | Healer mech serum if it selects this condition |
| Osteoporosis | Yes | Yes | Scarless |
| Cerebral artery stenosis | Yes | Yes | Cerebral stent `MSCerebralStentDO` |
| Cirrhosis | No | Yes | Scarless |
| Benign growth | Yes | Yes | Excision `ExciseBenignGrowth` or 6 days of vinacol |
| Blood cancer | Yes | No | 14 days of vinacol |

Bioregeneration can cure a stomach ulcer even though it lacks the `chronic` flag. Hepatitis K, Hansen–Kampff disease and latent tuberculosis qualify for the medic cycle. Scarless cannot select them.

<a id="craft"></a>
## 7. Production

| Output | Ingredients per batch | Bench |
|---|---|---|
| Sanitary kit ×1 | Tallow or honey ×1, ash ×2, coal ×2, textiles or leather ×10 | Campfire, open hearth, stove or medical table |
| Apothecary kit ×1 | Tallow ×3, ash ×3, salt ×2, soft clay ×2, wood or charcoal ×3, textiles ×10 | Open hearth, primitive prosthetics table, medical table or drug lab |
| Ethanol ×5 | Chemfuel ×20, sulfuric acid ×1 | Biorefinery `BiofuelRefinery` |
| Ethanol ×25 | Bottled alcohol ×2 | Pharmaceutical reactor `MSDrugMixer` |
| Neutroamine ×1 | Neutroflower petals ×8, salt ×2 | `DrugLab` |
| Neutroamine ×5 | Petals ×20, glycerol ×5, chemfuel ×10 | `DrugLab` |
| Neutroamine ×2 | Glycerol ×5, chemfuel ×20, phenol ×2, sulfuric acid ×2 | `DrugLab` |
| Neutroamine ×5 | Glycerol ×5, chemfuel ×10 | Pharmaceutical reactor |

Recipes using the medicinal plant filter accept aloe or herbal medicine. Glycerol requires ethanol. Beer is not accepted. The reactor needs power and a room temperature within the recipe range.

**Group vaccines.** Research `Vaccination`, bench `DrugLab`, yield 5 doses. Each batch needs 5 glycerol, 5 ethanol and 5 injectors plus the industrial medicine and neutroamine below.

| Group | Medicine | Neutroamine |
|---|---:|---:|
| Common viral | 2 | 8 |
| Severe viral / chronic bacterial | 3 | 12 |
| Acute bacterial / protozoal | 3 | 10 |

**Archite vaccine.** Clinic VIII, stim lab `MSStimLab`, yield 1 dose. One dose of each group vaccine, 2 archite capsules, 2 bio-microchips, 3 mechanite foundations `MSMetasis_Vial`, 1 glitterworld medicine, 10 neutroamine, 5 glycerol and 3 ethanol.

<a id="events"></a>
## 8. Earliest outbreak day

At 100%. Actual selection depends on biome and storyteller. Contact transmission and complications can occur earlier.

| Day | Events |
|---:|---|
| 15 | Common cold, strep throat, ear infection |
| 20 | Animal flu, muscle parasites |
| 25 | Flu, gut worms |
| 30 | Animal plague |
| 45 | Fibrous and sensory mechanites, lung worms |
| 60 | Malaria, measles, lymphatic mechanites, heartworms |
| 75 | Sleeping sickness, coronavirus |
| 90 | Plague, pneumonia, brain worms |
| 120 | Tuberculosis |
| 150 | Ebola, organ decay |

Shared age-related disease rolls for humanlike pawns start at age 21. Acne, injuries, infections and secondary complications are exempt.

For 15 conditions, the game also checks the number of full days since the game began. These limits apply to birthdays, checks between birthdays and pawn generation. Complications can occur earlier. Existing conditions remain active.

| Age-related conditions | 50% | 100% | 150% | 200% |
|---|---:|---:|---:|---:|
| Asthma, stomach ulcer | 13 | 25 | 38 | 50 |
| Inflammation, appendicitis | 20 | 40 | 60 | 80 |
| Necrosis, hepatitis K, benign growth | 25 | 50 | 75 | 100 |
| Hansen-Kampff disease | 33 | 65 | 98 | 130 |
| Heart artery blockage, cerebral artery stenosis, heart attack, stroke, multiple sclerosis | 40 | 80 | 120 | 160 |
| Carcinoma, blood cancer | 53 | 105 | 158 | 210 |

<a id="settings"></a>
## 9. Settings → HSK Medicine

**Restore defaults** sets all six sliders to 100%, enables realistic bandages and disables faster recovery. Communicable Diseases settings are unchanged.

- **Disease progression** — 80–110%, step 5%. Scales severity gain before immunity for 18 infections. Try 95% for a small colony with one surgeon.
- **Time until first outbreaks** - 50–200%, step 10%. Scales the minimum delays for outbreaks and the age-related conditions listed above. Days round to the nearest whole number, with halves rounded up. At 150%, flu becomes possible after 38 days, age-related stroke after 120 and plague after 135. Repeat intervals, contact transmission and complications are unchanged.
  - The Sickly trait uses the same minimum days as the storyteller. If no eligible disease has a positive weight in the biome, the roll is skipped. Roll frequency and disease weights stay the same.
- **Outbreak size** — 50–150%, step 10%. Scales the initial fraction of people or animals affected. At 50%, a 20–50% range becomes 10–25%. Eligible targets and event limits still apply. Contact transmission is unchanged.
- **Contagion** — Mod settings → Communicable Diseases → Germ Drop Rate. Controls how often infected pawns shed germs. The chance of infection per contact stays the same.
- **Complication frequency** — 0–200%, step 10%, default 100%. Divide the mean interval by the multiplier. A 10-day interval becomes 20 days at 50% or 5 days at 200%. At 0%, listed complications stop occurring. Existing complications remain.
  - 36 pairs in `MS_DiseaseTuning.xml` cover flu, coronavirus, plague, sepsis, tuberculosis, wound infection, inflammation, malaria, sleeping sickness, brain worms, heartworms, lungworms, gut worms, hepatitis K and leprosy.
  - Examples include wound infection → sepsis, sepsis → necrosis, coronavirus → pneumonia and worms → scarring. Latent tuberculosis reactivation and mandatory stage transitions remain unchanged.
- **Age-related disease frequency** — 0–300%, step 25%. Scales birthday chances and age-related disease rates between birthdays, including simulated history during pawn generation. Acne and complications of other diseases are unaffected.
- **Immune memory duration** — 0–300%, step 25%. Scales both phases of protection after future recoveries. At 200%, flu grants 20 + 20 days. At 0%, no new natural memory is granted. Vaccination and existing timers are unchanged.
- **Faster recovery** — off by default. Acute infections last about 20% less time on average. Severity gain, daily tending and drug effects ×1.15, immunity gain ×1.17, severity reduction after immunity ×1.50. Progression speeds up even before the first tend.
- Multipliers on the same rate stack multiplicatively. At 90% progression with faster recovery, severity gain is 90% × 1.15 = 103.5% of baseline. Cumulative parasite treatment is unaffected.

**Load order.** Requires Harmony, Biotech and Core SK. Load after SeedsPlease and before CONN when present. Do not separately enable Diseases Overhauled, Medical IVs, Medical Supplements, Secondary Immune Response or Communicable Diseases. HSK already provides Communicable Diseases.
