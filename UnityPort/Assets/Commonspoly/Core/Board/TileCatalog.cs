using System;
using System.Collections.Generic;
using System.Linq;
namespace Commonspoly.Core.Board {
 public static class TileCatalog {
  private static readonly TileDefinition[] Data = {
   new TileDefinition(0,"SALIDA","SALIDA",TileCategory.Corner,-8.67f,8.67f,2.24f,2.24f,"Punto de partida de todos los Personajes y Especuladores.",special:SpecialTileType.Start),
   new TileDefinition(1,"COSTA","Costa",TileCategory.Resource,-6.16f,8.67f,1.40f,3.36f,"Espacio litoral común para disfrute libre y protección de la biodiversidad marina.",GoodType.Environment),
   new TileDefinition(2,"HOSPITAL","Hospital",TileCategory.Resource,-4.62f,8.67f,1.40f,3.36f,"Infraestructura hospitalaria y de atención comunitaria integral.",GoodType.Health),
   new TileDefinition(3,"SIT_1","Situación",TileCategory.Situation,-3.08f,8.67f,1.40f,3.36f,"Toma una Carta de Situación y resuelve su impacto inmediato."),
   new TileDefinition(4,"COOPERATIVA","Cooperativa",TileCategory.InalienableCommon,-1.54f,8.67f,1.40f,3.36f,"Bien Común Inalienable. Otorga +2 Bienestar y +2 Legitimidad al visitarla.",state:GoodState.Common),
   new TileDefinition(5,"TRANVIA","Tranvía",TileCategory.Resource,0,8.67f,1.40f,3.36f,"Transporte público colectivo, accesible y descarbonizado.",GoodType.Urban),
   new TileDefinition(6,"MUSEO","Museo",TileCategory.Resource,1.54f,8.67f,1.40f,3.36f,"Acervo cultural, archivo vivo y memoria histórica libre.",GoodType.Knowledge),
   new TileDefinition(7,"JARDIN","Jardín",TileCategory.Resource,3.08f,8.67f,1.40f,3.36f,"Pulmón verde urbano y refugio climático de proximidad.",GoodType.Environment),
   new TileDefinition(8,"EDIFICIO_ABANDONADO","Edificio Abandonado",TileCategory.Resource,4.62f,8.67f,1.40f,3.36f,"Inmueble vacío susceptible de ocupación vecinal o especulación inmobiliaria.",GoodType.Urban),
   new TileDefinition(9,"SAUNA","Sauna",TileCategory.Resource,6.16f,8.67f,1.40f,3.36f,"Espacio de termalismo social, autocuidado y salud preventiva.",GoodType.Health),
   new TileDefinition(10,"BUROCRACIA","Burocracia",TileCategory.Corner,8.67f,8.67f,2.24f,2.24f,"Casilla Especial: Puedes pagar 6 Bienestar para convertir 1 Bien Privado en Público.",special:SpecialTileType.Bureaucracy),
   new TileDefinition(11,"GRANJA_ECO","Granja Eco",TileCategory.Resource,8.67f,6.16f,3.36f,1.40f,"Agroecología campesina y soberanía alimentaria sin agrotóxicos.",GoodType.Environment),
   new TileDefinition(12,"BIBLIOTECA","Biblioteca",TileCategory.Resource,8.67f,4.62f,3.36f,1.40f,"Acceso universal al conocimiento, préstamo de libros y herramientas.",GoodType.Knowledge),
   new TileDefinition(13,"SIT_2","Situación",TileCategory.Situation,8.67f,3.08f,3.36f,1.40f,"Toma una Carta de Situación y resuelve su impacto inmediato."),
   new TileDefinition(14,"RED_P2P","Red P2P",TileCategory.InalienableCommon,8.67f,1.54f,3.36f,1.40f,"Bien Común Inalienable. Infraestructura descentralizada: +2 Bienestar y +2 Legitimidad.",state:GoodState.Common),
   new TileDefinition(15,"SALA_CONCIERTOS","Sala de Conciertos",TileCategory.Resource,8.67f,0,3.36f,1.40f,"Espacio escénico autogestionado para la cultura comunitaria.",GoodType.Knowledge),
   new TileDefinition(16,"PARQUE_INFANTIL","Parque Infantil",TileCategory.Resource,8.67f,-1.54f,3.36f,1.40f,"Área lúdica comunitaria para la crianza colectiva y el juego libre.",GoodType.Urban),
   new TileDefinition(17,"HUERTO_URBANO","Huerto Urbano",TileCategory.InalienableCommon,8.67f,-3.08f,3.36f,1.40f,"Bien Común Inalienable. Cultivo vecinal solidario: +2 Bienestar y +2 Legitimidad.",state:GoodState.Common),
   new TileDefinition(18,"CENTRO_DETENCION","Centro de Detención",TileCategory.Special,8.67f,-4.62f,3.36f,1.40f,"Retención administrativa represiva. Requiere rescate solidario para liberarse.",special:SpecialTileType.DetentionCenter),
   new TileDefinition(19,"RESIDENCIA_MAYORES","Residencia de Mayores",TileCategory.Resource,8.67f,-6.16f,3.36f,1.40f,"Cuidados intergeneracionales dignos frente al abandono mercantil.",GoodType.Health),
   new TileDefinition(20,"TRAGEDIA_COMUNES","Tragedia de los Comunes",TileCategory.Corner,8.67f,-8.67f,2.24f,2.24f,"¡Alarma! Obliga a privatizar de inmediato 3 Bienes Comunes (los inalienables no sufren).",special:SpecialTileType.TragedyOfCommons),
   new TileDefinition(21,"PARQUE","Parque",TileCategory.Resource,6.16f,-8.67f,1.40f,3.36f,"Gran parque metropolitano abierto a toda la ciudadanía.",GoodType.Environment),
   new TileDefinition(22,"COLEGIO","Colegio",TileCategory.Resource,4.62f,-8.67f,1.40f,3.36f,"Escuela pública inclusiva y laica orientada al pensamiento crítico.",GoodType.Knowledge),
   new TileDefinition(23,"SIT_3","Situación",TileCategory.Situation,3.08f,-8.67f,1.40f,3.36f,"Toma una Carta de Situación y resuelve su impacto inmediato."),
   new TileDefinition(24,"CENTRO_SOCIAL","Centro Social",TileCategory.InalienableCommon,1.54f,-8.67f,1.40f,3.36f,"Bien Común Inalienable. Espacio liberado para reuniones: +2 Bienestar y +2 Legitimidad.",state:GoodState.Common),
   new TileDefinition(25,"SKATE_PARK","Skate Park",TileCategory.Resource,0,-8.67f,1.40f,3.36f,"Pistas juveniles autogestionadas y apropiación del espacio público.",GoodType.Urban),
   new TileDefinition(26,"PISCINA","Piscina Municipal",TileCategory.Resource,-1.54f,-8.67f,1.40f,3.36f,"Instalaciones acuáticas públicas para ocio y terapia física comunitaria.",GoodType.Health),
   new TileDefinition(27,"ESTACION_CARGA","Estación de Carga",TileCategory.Resource,-3.08f,-8.67f,1.40f,3.36f,"Energía renovable comunitaria y puntos de recarga limpia.",GoodType.Environment),
   new TileDefinition(28,"BANCO","Banco Privado",TileCategory.Special,-4.62f,-8.67f,1.40f,3.36f,"¡Trampa financiera! Si caes aquí pierdes 6 Puntos de Bienestar.",special:SpecialTileType.Bank),
   new TileDefinition(29,"RUTA_CICLISTA","Ruta Ciclista",TileCategory.Resource,-6.16f,-8.67f,1.40f,3.36f,"Vía ciclista protegida conectando barrios periféricos con el centro.",GoodType.Urban),
   new TileDefinition(30,"ASAMBLEA","Asamblea",TileCategory.Corner,-8.67f,-8.67f,2.24f,2.24f,"Democracia directa: Pierdes 2 Puntos de Bienestar pero ganas 2 de Legitimidad.",special:SpecialTileType.Assembly),
   new TileDefinition(31,"TIENDA_ECOLOGICA","Tienda Ecológica",TileCategory.InalienableCommon,-8.67f,-6.16f,3.36f,1.40f,"Bien Común Inalienable. Comercio justo cooperativo: +2 Bienestar y +2 Legitimidad.",state:GoodState.Common),
   new TileDefinition(32,"UNIVERSIDAD","Universidad",TileCategory.Resource,-8.67f,-4.62f,3.36f,1.40f,"Universidad pública libre, divulgación científica sin patentes abusivas.",GoodType.Knowledge),
   new TileDefinition(33,"SIT_4","Situación",TileCategory.Situation,-8.67f,-3.08f,3.36f,1.40f,"Toma una Carta de Situación y resuelve su impacto inmediato."),
   new TileDefinition(34,"HACKLAB","Hacklab",TileCategory.InalienableCommon,-8.67f,-1.54f,3.36f,1.40f,"Bien Común Inalienable. Laboratorio de código y soberanía tecno: +2 Bienestar y +2 Legitimidad.",state:GoodState.Common),
   new TileDefinition(35,"SALUD_MENTAL","Centro de Salud Mental",TileCategory.Resource,-8.67f,0,3.36f,1.40f,"Acompañamiento psicosocial colectivo frente a la soledad e incertidumbre.",GoodType.Health),
   new TileDefinition(36,"CASINO","Casino",TileCategory.Special,-8.67f,1.54f,3.36f,1.40f,"¡Trampa especulativa! Si caes aquí pierdes 6 Puntos de Legitimidad.",special:SpecialTileType.Casino),
   new TileDefinition(37,"CANTERA","Antigua Cantera",TileCategory.Resource,-8.67f,3.08f,3.36f,1.40f,"Zona degradada en proceso de restauración ecológica comunitaria.",GoodType.Environment),
   new TileDefinition(38,"CROWDFUNDING","Crowdfunding",TileCategory.Special,-8.67f,4.62f,3.36f,1.40f,"Caja de resistencia: Cada 1 Bienestar que dones a otro te otorga 2 de Legitimidad.",special:SpecialTileType.Crowdfunding),
   new TileDefinition(39,"INFRAESTRUCTURA","Infraestructura Eléctrica",TileCategory.Resource,-8.67f,6.16f,3.36f,1.40f,"Red comunitaria de autoconsumo solar distribuido.",GoodType.Urban),
   new TileDefinition(41,"COL_RIO","Río",TileCategory.AgoraEntry,-4.62f,5.45f,1.40f,1.80f,"Cauce vivo del río urbano. Vía de acceso hacia el Ágora Central.",GoodType.Environment,column:AgoraColumn.Bottom,columnIndex:1),
   new TileDefinition(42,"COL_CITAS","Centro de Citas",TileCategory.AgoraEntry,-3.82f,2.41f,1.45f,1.45f,"Espacio de afectos y vínculos libres. Segundo paso hacia el Ágora.",GoodType.Health,column:AgoraColumn.Bottom,columnIndex:2),
   new TileDefinition(43,"COL_TREN","Estación de Tren",TileCategory.AgoraEntry,-1.93f,3.33f,1.45f,1.45f,"Nodal de cercanías. ¡Tira el valor exacto para entrar al Ágora Central!",GoodType.Urban,column:AgoraColumn.Bottom,columnIndex:3),
   new TileDefinition(44,"COL_PRIMERAS_DATES","Primeras Citas",TileCategory.AgoraEntry,0.41f,3.88f,1.45f,1.45f,"Centro de cuidados y encuentros comunitarios.",GoodType.Health,column:AgoraColumn.Bottom,columnIndex:3),
   new TileDefinition(45,"COL_TEATRO","Teatro",TileCategory.AgoraEntry,5.45f,4.62f,1.80f,1.40f,"Teatro de las oprimidas. Acceso este hacia el Ágora Central.",GoodType.Knowledge,column:AgoraColumn.Right,columnIndex:1),
   new TileDefinition(46,"COL_INTERNET","Internet Libre",TileCategory.AgoraEntry,2.41f,3.82f,1.45f,1.45f,"Red comunitaria sin censura comercial. Camino al Ágora.",GoodType.Knowledge,column:AgoraColumn.Right,columnIndex:2),
   new TileDefinition(47,"COL_CALLE","Calle Peatonal",TileCategory.AgoraEntry,3.33f,1.93f,1.45f,1.45f,"Vía sin coches. ¡Tira el valor exacto para entrar al Ágora Central!",GoodType.Urban,column:AgoraColumn.Right,columnIndex:3),
   new TileDefinition(48,"COL_BANOS","Baños Públicos",TileCategory.AgoraEntry,3.88f,-0.41f,1.45f,1.45f,"Higiene digna y agua gratuita. Acceso norte hacia el Ágora.",GoodType.Health,column:AgoraColumn.Top,columnIndex:1),
   new TileDefinition(49,"COL_YOGA","Centro de Yoga",TileCategory.AgoraEntry,4.62f,-5.45f,1.40f,1.80f,"Salud somática y respiración colectiva. Camino al Ágora.",GoodType.Health,column:AgoraColumn.Top,columnIndex:1),
   new TileDefinition(50,"COL_RESERVA","Reserva Natural",TileCategory.AgoraEntry,3.82f,-2.41f,1.45f,1.45f,"Santuario de flora autóctona. ¡Tira el valor exacto para entrar al Ágora Central!",GoodType.Environment,column:AgoraColumn.Top,columnIndex:3),
   new TileDefinition(51,"COL_POLI","Polideportivo",TileCategory.AgoraEntry,1.93f,-3.33f,1.45f,1.45f,"Deporte de base no competitivo. Acceso oeste hacia el Ágora.",GoodType.Health,column:AgoraColumn.Left,columnIndex:1),
   new TileDefinition(52,"COL_GRIFO","Agua del Grifo",TileCategory.AgoraEntry,-0.41f,-3.88f,1.45f,1.45f,"Derecho humano al agua potable universal. Camino al Ágora.",GoodType.Environment,column:AgoraColumn.Left,columnIndex:2),
   new TileDefinition(53,"COL_MERCADO","Mercado de Abastos",TileCategory.AgoraEntry,-5.45f,-4.62f,1.80f,1.40f,"Comercio barrial de cercanía. ¡Tira el valor exacto para entrar al Ágora Central!",GoodType.Urban,column:AgoraColumn.Left,columnIndex:1),
   new TileDefinition(54,"COL_TAP_WATER","Agua Potable",TileCategory.AgoraEntry,-2.41f,-3.82f,1.45f,1.45f,"Gestión pública y comunitaria del agua.",GoodType.Environment,column:AgoraColumn.Left,columnIndex:2),
   new TileDefinition(55,"COL_MARKET","Mercado",TileCategory.AgoraEntry,-3.33f,-1.93f,1.45f,1.45f,"Mercado de abastos local y cooperativo.",GoodType.Urban,column:AgoraColumn.Left,columnIndex:3),
   new TileDefinition(56,"COL_CASINO","Casino Anillo",TileCategory.AgoraEntry,-3.88f,0.41f,1.45f,1.45f,"Espacio de debate y resistencia económica.",GoodType.Knowledge,column:AgoraColumn.Left,columnIndex:3),
   new TileDefinition(100,"AGORA_CENTRAL","ÁGORA CENTRAL",TileCategory.AgoraCenter,0,0,4.20f,4.20f,"El corazón asambleario de Commonspoly. ¡Reunid a 3 personajes con suficiente Legitimidad colectiva para desprivatizar una categoría entera de bienes!")
  };
  private static readonly Dictionary<int,TileDefinition> ById=Data.ToDictionary(t=>t.Id);
  public static IReadOnlyList<TileDefinition> All=>Data;
  public static TileDefinition GetById(int id)=>ById.TryGetValue(id,out var tile)?tile:throw new KeyNotFoundException("Unknown tile ID "+id);
  public static bool TryGetById(int id,out TileDefinition tile)=>ById.TryGetValue(id,out tile);
  public static void Validate() {
   if(Data.Length!=57) throw new InvalidOperationException("Expected 57 source board nodes; got "+Data.Length);
   if(ById.Count!=Data.Length) throw new InvalidOperationException("Duplicate tile IDs.");
   if(GetById(100).Category!=TileCategory.AgoraCenter) throw new InvalidOperationException("Agora center metadata mismatch.");
  }
 }
}