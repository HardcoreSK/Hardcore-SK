ru=stage/'HSK/Languages/Russian'
tr=base/'Sources/3159809496/1.6'
copy(tr/'Languages/Russian/Strings',ru/'Strings')
# Preserve the hatchery numbers and two-part nicknames. All three tokens must
# fit in a NameTriple without introducing whitespace or Latin fallback.
names=ru/'Strings/Name/Anty'
parts={
 'First':"""Мята Липа Роза Слива Сосна Ива Верба Осина Вишня Малина Брусника Клюква Морошка Ежевика Рябина
 Груша Дыня Айва Корица Ваниль Гвоздика Горчица Тмин Имбирь Перец Укроп Мак Лавр Мускат Анис Шафран Рис Мёд
 Крекер Печенье Булочка Конфета Карамель Шоколад Ирис Леденец Сахар Пастила Вафля Бисквит Зефир Соль
 Корж Пирог Крем Кекс Сыр Сливки Дрожжи Солод Желток Мука Воск Пыльца Лист Крапива Лоза Хвоя Трава
 Медуница Полынь Акация Лилия Лотос Сакура Бамбук Клевер Колос Лён Хлопок Шёлк Кость Панцирь Смола
 Янтарь Сталь Серебро Золото Гранит Сланец Кремень Мрамор Графит Обсидиан Кварц Базальт Оникс Нефрит Яшма
 Песок Глина Пыль Зола Сажа Снег Лёд Иней Град Дым Пепел Ветер Буря Огонь Пламя Гроза Сумрак Заря Луна
 Тень Свет Кислота Порох Шрапнель Граната Взрыв Мина Пуля Плазма Арбалет Копьё Сабля Щит Рой Гром""".split(),
 'Side':"""Искра Капля Крошка Осколок Жало Игла Шип Лепесток Струна Крыло Пятнышко Жилка Лезвие Хватка
 Стрела Дробинка Звено Бусина Лапка Коготь След Тропа Нить Звезда Роса Чешуйка Семечко Пружина Резец""".split(),
 'Last':[f'{c}-{i:03d}' for c in 'АБВГДЕЖЗИКЛМНОПРСТУФХЦЧШЭЮЯ' for i in range(1,101)]
}
for part,words in parts.items():
 assert len(set(words))==len(words) and all(re.fullmatch('[А-ЯЁа-яё0-9-]+',s) for s in words)
 (names/(part+'.txt')).write_text('\n'.join(words)+'\n',encoding='utf8',newline='\n')
trans=defaultdict(dict)
for folder in ['','Compatibility/DLC/Bio1.5','Compatibility/DLC/Royal1.5']:
 for path in sorted((tr/folder/'Languages/Russian/DefInjected').rglob("*.xml")):
  kind=path.parent.name
  if path.name=='Recipes_Add_Make.xml':continue
  t=path.read_text(encoding="utf-8-sig").replace('descriptionription','description').replace('<  <','<')
  for x in ET.fromstring(t):
   key=x.tag.split('.')[0]
   if key not in db[kind] or not x.text:continue
   if key in ('AntypawnName','Antypawn_rule'):continue
   tag=x.tag
   if tag.startswith('AntyQueenbirth.comps.') or tag in ('NylanderiaBuff.debugLabelExtra','Anty.tools.1.label'):continue
   if (tag.startswith('Chemicaldissolution') or tag.startswith('glueBomb.')) and 'TendedWell' in tag:tag=tag.replace('comps.1.','comps.2.').replace('comps.0.','comps.1.')
   if tag.endswith('.useLabel'):tag=tag.replace('comps.0.','comps.1.')
   if tag.endswith('.chargeNoun'):tag=tag.replace('comps.1.','comps.3.')
   trans[kind][tag]=x.text.strip()
terms={}
for line in (base/'Project/terms.txt').read_text(encoding="utf-8").splitlines():
 if not line:continue
 ids,*words=line.split('|')
 for identifier in ids.split():terms[identifier]=words
for index in "ABCD":
 terms['AT_AP_SideCloth_AdditionalPower_'+index]=['силовой модуль '+index,'Дополнительный силовой модуль панциря.']
for kind,objects in db.items():
 for identifier,definition in objects.items():
  alias=re.sub(r'BackStory(_B)?$','',identifier)
  if alias not in terms and alias.endswith(('_A','_B')):alias=alias[:-2]
  if alias not in terms:continue
  for field,pos in (('label',0),('description',1),('jobString',2),('title',0),('titleShort',0)):
   if definition.findtext(field) and len(terms[alias])>pos:
    trans[kind][identifier+'.'+field]=terms[alias][pos]
extra=base/'Project/ru.tsv'
if extra.exists():
 for line in extra.read_text(encoding='utf8').splitlines():
  if not line.strip():continue
  kind,key,val=line.split('|',2)
  trans[kind][key]=val
for n,v in db['ThingDef'].items():
 if (n.startswith("Mote_") or n=="AT_Mote_LinkLine") and not v.findtext('label') and v.get('Abstract','').lower()!='true':trans['ThingDef'][n+'.label']='визуальный эффект'
missing=[]
for kind,m in db.items():
 for n,d in m.items():
  for field in ('label','title','titleShort','description','jobString','discoveredLetterTitle','discoveredLetterText','labelShort','pawnLabel','gerundLabel','verb','gerund'):
   if d.findtext(field,'').strip() and f'{n}.{field}' not in trans[kind]:
    missing.append('|'.join((kind,n+'.'+field,d.findtext(field).strip().replace('\n',' ')[:90])))
(reports/'missing.txt').write_text('\n'.join(sorted(missing)),encoding='utf8')
for kind,data in trans.items():
 if not data:continue
 root=ET.Element('LanguageData')
 for k,v in sorted(data.items()):ET.SubElement(root,k).text=v
 xmlsave(root,ru/('Keyed' if kind=='Keyed' else 'DefInjected/'+kind)/'HSK_Anty.xml')
print('Translations',sum(map(len,trans.values())),'missing',len(missing))
