import { LocaleContent } from './types';

export const enContent: LocaleContent = {
  tiles: {
    0: { name: 'START', description: 'Starting point for all Characters and Speculators.' },
    1: { name: 'Coastline', description: 'Shared coastal commons for open enjoyment and marine biodiversity protection.' },
    2: { name: 'Hospital', description: 'Comprehensive community healthcare and public hospital infrastructure.' },
    3: { name: 'Situation', description: 'Draw a Situation Card and resolve its immediate impact.' },
    4: { name: 'Cooperative', description: 'Inalienable Common Good. Grants +2 Wellness and +2 Legitimacy when visited.' },
    5: { name: 'Tramway', description: 'Accessible, decarbonized collective public transit.' },
    6: { name: 'Museum', description: 'Cultural repository, living archive, and free historical memory.' },
    7: { name: 'Garden', description: 'Urban green lung and neighborhood climate shelter.' },
    8: { name: 'Abandoned Building', description: 'Vacant property open to neighborhood occupation or real-estate speculation.' },
    9: { name: 'Sauna', description: 'Social thermal bath space for self-care and preventive health.' },
    10: { name: 'Bureaucracy', description: 'Special Tile: Pay 6 Wellness to convert 1 Private Good into a Public Good.' },
    11: { name: 'Eco Farm', description: 'Peasant agroecology and pesticide-free food sovereignty.' },
    12: { name: 'Library', description: 'Universal access to knowledge, book lending, and shared tools.' },
    13: { name: 'Situation', description: 'Draw a Situation Card and resolve its immediate impact.' },
    14: { name: 'P2P Network', description: 'Inalienable Common Good. Decentralized infrastructure: +2 Wellness and +2 Legitimacy.' },
    15: { name: 'Concert Hall', description: 'Self-managed performing venue for community culture.' },
    16: { name: 'Playground', description: 'Community play area for collective parenting and free play.' },
    17: { name: 'Urban Garden', description: 'Inalienable Common Good. Solidarity neighborhood farming: +2 Wellness and +2 Legitimacy.' },
    18: { name: 'Detention Center', description: 'Repressive administrative detention. Requires solidarity bail to be freed.' },
    19: { name: 'Senior Residence', description: 'Dignified intergenerational care standing against market neglect.' },
    20: { name: 'Tragedy of the Commons', description: 'Alarm! Forces immediate privatization of 3 Common Goods (inalienable ones are safe).' },
    21: { name: 'Park', description: 'Large metropolitan park open to every citizen.' },
    22: { name: 'School', description: 'Inclusive, secular public school focused on critical thinking.' },
    23: { name: 'Situation', description: 'Draw a Situation Card and resolve its immediate impact.' },
    24: { name: 'Social Center', description: 'Inalienable Common Good. Liberated meeting space: +2 Wellness and +2 Legitimacy.' },
    25: { name: 'Skate Park', description: 'Youth self-managed ramps and reclamation of public space.' },
    26: { name: 'Municipal Pool', description: 'Public aquatic facilities for leisure and community physical therapy.' },
    27: { name: 'Charging Station', description: 'Community renewable energy and clean charging hubs.' },
    28: { name: 'Private Bank', description: 'Financial trap! Landing here costs you 6 Wellness Points.' },
    29: { name: 'Bike Lane', description: 'Protected cycling corridor linking outer neighborhoods to the center.' },
    30: { name: 'Assembly', description: 'Direct democracy: Lose 2 Wellness Points but gain 2 Legitimacy.' },
    31: { name: 'Eco Shop', description: 'Inalienable Common Good. Cooperative fair trade: +2 Wellness and +2 Legitimacy.' },
    32: { name: 'University', description: 'Open public university and scientific outreach free from abusive patents.' },
    33: { name: 'Situation', description: 'Draw a Situation Card and resolve its immediate impact.' },
    34: { name: 'Hacklab', description: 'Inalienable Common Good. Code lab and tech sovereignty: +2 Wellness and +2 Legitimacy.' },
    35: { name: 'Mental Health Center', description: 'Collective psychosocial support against isolation and uncertainty.' },
    36: { name: 'Casino', description: 'Speculative trap! Landing here costs you 6 Legitimacy Points.' },
    37: { name: 'Old Quarry', description: 'Degraded zone undergoing community ecological restoration.' },
    38: { name: 'Crowdfunding', description: 'Resistance fund: Every 1 Wellness donated to another player grants you 2 Legitimacy.' },
    39: { name: 'Power Grid', description: 'Community network for distributed solar self-consumption.' },
    41: { name: 'River', description: 'Living urban river channel. Access path toward the Central Agora.' },
    42: { name: 'Dating Center', description: 'Space for affection and free relationships. Second step toward the Agora.' },
    43: { name: 'Train Station', description: 'Commuter rail hub. Roll the exact number to enter the Central Agora!' },
    45: { name: 'Theater', description: 'Theater of the oppressed. Eastern access toward the Central Agora.' },
    46: { name: 'Free Internet', description: 'Community network without commercial censorship. Path to the Agora.' },
    47: { name: 'Pedestrian Street', description: 'Car-free avenue. Roll the exact number to enter the Central Agora!' },
    48: { name: 'Public Baths', description: 'Dignified hygiene and free water. Northern access toward the Agora.' },
    49: { name: 'Yoga Center', description: 'Somatic health and collective breathing. Path to the Agora.' },
    50: { name: 'Nature Reserve', description: 'Native flora sanctuary. Roll the exact number to enter the Central Agora!' },
    51: { name: 'Sports Center', description: 'Non-competitive grassroots sports. Western access toward the Agora.' },
    52: { name: 'Tap Water', description: 'Universal human right to clean drinking water. Path to the Agora.' },
    53: { name: 'Food Market', description: 'Local neighborhood produce market. Roll the exact number to enter the Central Agora!' },
    100: { name: 'CENTRAL AGORA', description: 'The assembly heart of Commonspoly. Gather 3 characters with enough collective Legitimacy to de-privatize an entire category of goods!' }
  },
  globalCards: {
    g_clima: {
      title: 'Extreme Heatwave & Climate Shelters',
      quote: '"The planet is not for sale, it is to be defended."',
      description: 'An unprecedented heatwave sweeps the metropolis. Common environmental goods shield residents; every character gains +1 Wellness if at least 3 Environment goods are Common.',
      outcomes: {
        success: 'Thanks to common green shelters, every character gains +1 Wellness Point!',
        fail: 'The heat intensifies, and there are not enough consolidated common green spaces yet.'
      }
    },
    g_huelga_cuidados: {
      title: 'General Care Strike',
      quote: '"If those who care stop, the world collapses."',
      description: 'Domestic workers and feminist collectives fill the squares. The entire community reflects on the reproductive value of life. Every character gains +2 Legitimacy Points.',
      outcomes: {
        default: 'The care strike strengthens collective bonds! Every character receives +2 Legitimacy Points.'
      }
    },
    g_fondos_buitre: {
      title: 'Real-Estate Vulture Fund Offensive',
      quote: '"Housing is a right, not a commodity."',
      description: 'International speculative pressure hits the rental market. Each character with fewer than 4 Wellness Points loses 1 Wellness Point due to rising living costs.',
      outcomes: {
        default: 'The cost-of-living surge hits the most vulnerable ({count} characters lose 1 Wellness).'
      }
    },
    g_ciencia_abierta: {
      title: 'Open Science & Free Vaccines Pact',
      quote: '"Human knowledge belongs to humanity."',
      description: 'Rebel scientists release crucial medical patents. If at least 2 Knowledge goods have been turned into Commons, every character recovers +1 Wellness Point.',
      outcomes: {
        success: 'Releasing medical patents brings relief to everyone! All players gain +1 Wellness.',
        fail: 'Knowledge remains locked in corporate private hands; the relief did not trigger.'
      }
    },
    g_asamblea_barrial: {
      title: 'Decentralized Neighborhood Assembly',
      quote: '"From the bottom up, together."',
      description: 'Neighborhoods self-organize to coordinate solidarity pantries and mutual aid networks. Every character gains +1 Legitimacy and +1 Wellness Point.',
      outcomes: {
        default: 'The neighborhood assembly strengthens community fabric! Everyone gains +1 Wellness and +1 Legitimacy.'
      }
    },
    g_inflacion: {
      title: 'Energy Crisis & Speculative Inflation',
      quote: '"Profits land in tax havens while bills skyrocket."',
      description: 'Power corporations hike utility rates. Every character loses 1 Wellness Point unless standing on a Common Good tile.',
      outcomes: {
        default: 'Skyrocketing bills: {count} unprotected characters outside common goods lose 1 Wellness.'
      }
    },
    g_red_solidaridad: {
      title: 'Federal Food Sovereignty Network',
      quote: '"Eating is a political act."',
      description: 'Agroecological farmers distribute fresh food baskets at fair prices in social centers. Every character in the game gains +1 Wellness Point.',
      outcomes: {
        default: 'Fresh agroecological baskets for everyone! Each character gains +1 Wellness.'
      }
    },
    g_auditoria_deuda: {
      title: 'Citizen Audit of Illegitimate Debt',
      quote: '"We do not owe, we do not pay; public wealth is not bailed out in the shadows."',
      description: 'A neighborhood platform audits abusive public contracts. If there are at least 6 Public or Common goods, each character gains +2 Legitimacy.',
      outcomes: {
        success: 'Successful audit ({count} protected goods)! The whole table gains +2 Legitimacy.',
        fail: 'Financial opacity stalls the audit: more public or common goods are still needed.'
      }
    },
    g_agua_comun: {
      title: 'Remunicipalization & Community Water Governance',
      quote: '"Water is life, not a stock dividend."',
      description: 'Neighborhood councils reclaim the water cycle. Characters with fewer than 5 Wellness Points recover +2 Wellness Points.',
      outcomes: {
        boosted: 'Common water for all! {count} vulnerable characters recover +2 Wellness.',
        stable: 'All players already enjoy stable hydration and wellness.'
      }
    },
    g_soberania_tecnologica: {
      title: 'Free Software & Mesh Networks Summit',
      quote: '"Open source, infrastructure in the hands of those who inhabit it."',
      description: 'Hacklabs and libraries deploy free networks without corporate tracking. Characters with Share ≥ 4 gain +2 Legitimacy.',
      outcomes: {
        default: 'Federated networks live: {count} knowledge stewards gain +2 Legitimacy.'
      }
    },
    g_derecho_ciudad: {
      title: 'Tenants Unions in Action',
      quote: '"Homes for living in, not for speculation."',
      description: 'Organized apartment blocks halt abusive rent hikes. If at least 2 Urban goods are Common, every character gains +1 Wellness and +1 Legitimacy.',
      outcomes: {
        success: 'Neighborhood victory against gentrification! Everyone gains +1 Wellness and +1 Legitimacy.',
        fail: 'The housing market remains tense; consolidating common urban goods will unlock momentum.'
      }
    },
    g_semillas_libres: {
      title: 'Open Native Seed Bank',
      quote: '"No corporation should patent the basis of life."',
      description: 'Urban gardens and farms exchange open varieties. Every character with Regenerate ≥ 3 gains +2 Wellness.',
      outcomes: {
        default: 'Shared community harvest: {count} characters gain +2 Wellness.'
      }
    },
    g_turismo_depredador: {
      title: 'Tourist Platform Pressure',
      quote: '"When a neighborhood becomes a showcase, it empties of neighbors."',
      description: 'Speculators encroach on the urban core. If there are more Private Urban goods than Common ones, every character loses 1 Legitimacy.',
      outcomes: {
        hit: 'Over-tourism hollows out neighborhoods: each character loses 1 Legitimacy Point.',
        safe: 'Organized neighbors stop illegal short-term rentals without losses.'
      }
    },
    g_transicion_energetica: {
      title: 'Solar Energy Communities',
      quote: '"The sun belongs to all, and so does the community kilowatt."',
      description: 'Cooperative rooftops feed clean power into the neighborhood. Every character gains +1 Wellness Point.',
      outcomes: {
        default: 'Shared self-consumption running: each character receives +1 Wellness Point.'
      }
    },
    g_renta_basica: {
      title: 'Universal Basic Income Pilot',
      quote: '"Guaranteeing existence frees up time for the commons."',
      description: 'Unconditional support reduces precarity. Every character with fewer than 6 Wellness gains +2 Wellness Points.',
      outcomes: {
        default: 'Dignified floor guaranteed: {count} characters receive +2 Wellness.'
      }
    },
    g_banco_tiempo: {
      title: 'Metropolitan Time Bank Network',
      quote: '"An hour of your care is worth the same as an hour of mine."',
      description: 'Solidarity exchange of skills and care equalizes standing. The entire table gains +1 Wellness and +1 Legitimacy.',
      outcomes: {
        default: 'Reciprocal neighborhood exchange! Every character gains +1 Wellness and +1 Legitimacy.'
      }
    },
    g_patentes_salud: {
      title: 'Cuts & Copays in Marketized Healthcare',
      quote: '"Healthcare is not a cash register."',
      description: 'Private clinics tighten fees. Characters with Care < 4 lose 1 Wellness unless standing on a Common or Inalienable tile.',
      outcomes: {
        default: 'Regressive healthcare copay: {count} characters lose 1 Wellness Point.'
      }
    },
    g_educacion_popular: {
      title: 'Popular Universities in the Squares',
      quote: '"No one educates anyone alone; we educate ourselves in community."',
      description: 'Open workshops on critical thinking and political ecology. Every character gains +2 Legitimacy Points.',
      outcomes: {
        default: 'Vibrant collective debate! All characters gain +2 Legitimacy Points.'
      }
    },
    g_movilidad_sostenible: {
      title: 'Car-Free Day & Free Transit',
      quote: '"Reclaiming the streets means reclaiming encounter."',
      description: 'Bike lanes and free trams connect every district. All non-detained characters gain +1 Wellness.',
      outcomes: {
        default: 'Breathable city: {count} active characters gain +1 Wellness Point.'
      }
    },
    g_fondo_resiliencia: {
      title: 'Common Fund Against Speculative Harassment',
      quote: '"Touch one of us, and we all answer back."',
      description: 'If any player is detained or has Wellness ≤ 2, peers pool virtual support to grant +2 emergency rescue Wellness.',
      outcomes: {
        rescue: 'Emergency mutual aid activated for {count} vulnerable comrades (+2 Wellness).',
        preventive: 'The common fund strengthens preventive cohesion (+1 Legitimacy for everyone).'
      }
    }
  },
  situationCards: {
    sit_taller_reparacion: {
      title: 'People’s Self-Repair Workshop',
      description: 'You find a collective teaching people how to fix bicycles and home appliances.',
      impactText: 'Gain +2 Wellness Points and +1 Legitimacy Point.',
      outcomes: {
        default: '{name} learned to repair tools autonomously (+2 Wellness, +1 Legitimacy).'
      }
    },
    sit_redada: {
      title: 'Police Stop & Racial Profiling',
      description: 'Officers conduct random ID checks across public transit.',
      impactText: 'Without citizenship you lose 2 Wellness Points from harassment; with citizenship you gain +1 Legitimacy for intervening.',
      outcomes: {
        noCitizen: '{name} suffered immigration stop harassment (-2 Wellness).',
        citizen: '{name} stood in solidarity as a witness halting institutional abuse (+1 Legitimacy).'
      }
    },
    sit_caja_resistencia: {
      title: 'Contribution to the Resistance Fund',
      description: 'A neighborhood strike needs financial backing to hold its ground.',
      impactText: 'You donate 1 Wellness Point to the collective fund and gain +2 Legitimacy Points.',
      outcomes: {
        default: '{name} donated to the community resistance fund (-1 Wellness, +2 Legitimacy).'
      }
    },
    sit_desalojo_frenado: {
      title: 'Stop Evictions in the Neighborhood',
      description: 'Hundreds sit in the doorway blocking the eviction of a working family.',
      impactText: 'Gain +3 Legitimacy Points thanks to the grassroots victory.',
      outcomes: {
        default: 'Eviction halted at the doorway! {name} boosts movement morale (+3 Legitimacy).'
      }
    },
    sit_agotamiento: {
      title: 'Activist Burnout Syndrome',
      description: 'Endless meetings and task overload take their toll on you.',
      impactText: 'You must rest: Lose 2 Wellness Points while receiving empathy from comrades.',
      outcomes: {
        default: '{name} needs to slow down and receive care (-2 Wellness).'
      }
    },
    sit_server_comunitario: {
      title: 'Autonomous Community Server Node',
      description: 'You deploy a node on a neighborhood mesh network to share free knowledge.',
      impactText: 'Gain +2 Legitimacy Points.',
      outcomes: {
        default: '{name} deployed sovereign digital infrastructure (+2 Legitimacy).'
      }
    },
    sit_asamblea_inquilinas: {
      title: 'Rent Strike Tenant Block Assembly',
      description: 'You organize neighbors to bargain collectively against a corporate landlord.',
      impactText: 'Gain +2 Legitimacy and +1 Wellness from housing security.',
      outcomes: {
        default: '{name} coordinates the tenant block assembly (+1 Wellness, +2 Legitimacy).'
      }
    },
    sit_huerta_escolar: {
      title: 'Agroecological Beds in the Schoolyard',
      description: 'You join teachers and families for autumn community planting.',
      impactText: 'Gain +2 Wellness Points.',
      outcomes: {
        default: '{name} harvests fresh greens in the school garden (+2 Wellness).'
      }
    },
    sit_multa_protesta: {
      title: 'Administrative Fine for Peaceful Protest',
      description: 'Gag laws penalize a visible action defending a green space.',
      impactText: 'Lose 1 Wellness Point in legal procedures, but gain +2 Legitimacy.',
      outcomes: {
        default: '{name} faces a solidarity protest fine (-1 Wellness, +2 Legitimacy).'
      }
    },
    sit_radio_libre: {
      title: 'Late-Night Show on Free Community Radio',
      description: 'You broadcast commons reclamation campaigns over local community FM.',
      impactText: 'Gain +2 Legitimacy Points and +1 Wellness Point.',
      outcomes: {
        default: '{name} amplifies the neighborhood voice on free radio (+1 Wellness, +2 Legitimacy).'
      }
    },
    sit_cuidados_compartidos: {
      title: 'Rotating Childcare & Mutual Care Group',
      description: 'Several families share afternoon care shifts to free up living time.',
      impactText: 'Recover +3 Wellness Points.',
      outcomes: {
        default: '{name} enjoys freed-up time thanks to shared care (+3 Wellness).'
      }
    },
    sit_especulacion_alquiler: {
      title: 'Sudden Utility & Rent Hike',
      description: 'The landlord demands an abusive increase at lease renewal.',
      impactText: 'If you are LOWER class lose 2 Wellness; otherwise lose 1 Wellness.',
      outcomes: {
        default: '{name} endures speculative price gouging (-{loss} Wellness).'
      }
    },
    sit_comedor_popular: {
      title: 'Collective Community Kitchen',
      description: 'You cook community meals using surplus produce from local markets.',
      impactText: 'Gain +2 Wellness and +1 Legitimacy.',
      outcomes: {
        default: '{name} shares a meal at the community kitchen (+2 Wellness, +1 Legitimacy).'
      }
    },
    sit_bici_taller: {
      title: 'Critical Mass & Mobility Workshops',
      description: 'You ride together demanding protected bike lanes across major avenues.',
      impactText: 'Gain +1 Wellness and +2 Legitimacy.',
      outcomes: {
        default: '{name} takes to the streets by bike (+1 Wellness, +2 Legitimacy).'
      }
    },
    sit_brecha_digital: {
      title: 'Proprietary Licenses & Digital Divide',
      description: 'An educational platform enforces mandatory subscriptions and blocks open access.',
      impactText: 'Lose 1 Legitimacy if Share < 4; otherwise gain +1 Legitimacy by liberating study notes.',
      outcomes: {
        highShare: '{name} bypasses the paywall with open resources (+1 Legitimacy).',
        lowShare: '{name} is locked out by closed licenses (-1 Legitimacy).'
      }
    },
    sit_apoyo_mutuo: {
      title: 'Emergency Solidarity Pantry',
      description: 'You distribute staple baskets to households hit by unemployment.',
      impactText: 'Gain +2 Legitimacy from community ties built.',
      outcomes: {
        default: '{name} strengthens the solidarity food pantry (+2 Legitimacy).'
      }
    },
    sit_reconversion_solar: {
      title: 'Neighborhood Solar Panel Installation',
      description: 'You help assemble a photovoltaic micro-grid on the social center roof.',
      impactText: 'Gain +2 Wellness and +1 Legitimacy.',
      outcomes: {
        default: '{name} connects clean neighborhood power (+2 Wellness, +1 Legitimacy).'
      }
    },
    sit_guarderia_comunitaria: {
      title: 'Self-Managed Popular Nursery',
      description: 'Neighbors and educators open a free, multilingual childcare space.',
      impactText: 'Gain +2 Wellness and +2 Legitimacy.',
      outcomes: {
        default: '{name} launches the community nursery (+2 Wellness, +2 Legitimacy).'
      }
    },
    sit_corte_suministro: {
      title: 'Power Shutoff from Energy Poverty',
      description: 'A utility retailer cuts off electricity without warning during a cold snap.',
      impactText: 'Lose 2 Wellness Points coping with the emergency.',
      outcomes: {
        default: '{name} resists an unjust power shutoff (-2 Wellness).'
      }
    },
    sit_archivo_memoria: {
      title: 'Digitizing the Living Neighborhood Archive',
      description: 'You collect photos, minutes, and testimonies of local historical struggles.',
      impactText: 'Gain +2 Legitimacy preserving shared memory.',
      outcomes: {
        default: '{name} documents neighborhood memory in the public domain (+2 Legitimacy).'
      }
    },
    sit_banco_herramientas: {
      title: 'Library of Things & Tool Bank',
      description: 'Instead of buying individual drills, the neighborhood shares a common inventory.',
      impactText: 'Gain +2 Wellness and +1 Legitimacy.',
      outcomes: {
        default: '{name} inaugurates the shared tool library (+2 Wellness, +1 Legitimacy).'
      }
    },
    sit_defensa_costa: {
      title: 'Community Coast & Wetlands Cleanup',
      description: 'Eco-volunteers remove plastics and restore dunes facing a private resort.',
      impactText: 'Gain +1 Wellness and +2 Legitimacy.',
      outcomes: {
        default: '{name} defends the coastal commons (+1 Wellness, +2 Legitimacy).'
      }
    },
    sit_medicina_integrativa: {
      title: 'Community Mental Health & Care Clinic',
      description: 'Mutual listening groups ease everyday anxiety without commercial medicalization.',
      impactText: 'Recover +3 Wellness Points.',
      outcomes: {
        default: '{name} receives collective psychosocial support (+3 Wellness).'
      }
    },
    sit_consulta_ciudadana: {
      title: 'Participatory Budgeting Public Vote',
      description: 'You mobilize hundreds of neighbors to vote direct investment into public goods.',
      impactText: 'Gain +3 Legitimacy Points.',
      outcomes: {
        default: '{name} leads the participatory ballot (+3 Legitimacy).'
      }
    }
  },
  characters: {
    carolina: {
      bio: 'I am a Salvadoran domestic worker fighting for the labor rights of migrant women.',
      identityTag: 'Middle-class Latina heterosexual woman · Without citizenship',
      uniqueBonusTitle: 'Mutual Care Network',
      uniqueBonusShort: '-1 Health cost · +1 Wellness on rescue',
      uniqueBonusDesc: 'Reduces Wellness cost by 1 additional point when transforming Health Goods and recovers +1 Wellness when rescuing a detained comrade.'
    },
    chelsea: {
      bio: 'I am a trans woman, digital security expert, and LGBT activist.',
      identityTag: 'Middle-class white heterosexual woman · Without citizenship',
      uniqueBonusTitle: 'Open Digital Culture',
      uniqueBonusShort: '-1 Knowledge cost · +1 Legitimacy on Knowledge tiles',
      uniqueBonusDesc: 'Reduces cost by 1 additional point when transforming Knowledge Goods and gains +1 extra Legitimacy when visiting Knowledge tiles.'
    },
    matsuko: {
      bio: 'I am an actor and activist advocating for drag culture and the gay community.',
      identityTag: 'Upper-class Asian gay man · With citizenship',
      uniqueBonusTitle: 'Cultural Agitation',
      uniqueBonusShort: '+1 extra Legitimacy when communalizing any good',
      uniqueBonusDesc: 'Public visibility inspires the assembly: each time a resource is elevated to a Common Good, gains +1 extra collective Legitimacy.'
    },
    moha: {
      bio: 'I am an anti-racist activist interested in narratives for the right to a diverse, inclusive city.',
      identityTag: 'Lower-class Black gay man · With citizenship',
      uniqueBonusTitle: 'Right to the City',
      uniqueBonusShort: '-1 Urban cost · +1 Wellness passing Start',
      uniqueBonusDesc: 'Reduces cost by 1 additional point when transforming Urban Goods and gains +1 extra Wellness whenever passing or landing on Start.'
    },
    prafulla: {
      bio: 'I am a cook in a mobile solidarity kitchen serving organic Indian food.',
      identityTag: 'Middle-class Black heterosexual man · Without citizenship',
      uniqueBonusTitle: 'Solidarity Mobile Kitchen',
      uniqueBonusShort: '-1 Urban cost · +1 Wellness on Public Goods',
      uniqueBonusDesc: 'Reduces Urban Goods cost by 1 additional point and adds +1 extra Wellness when passing or resting on any Public Good.'
    },
    temple: {
      bio: 'I am a veterinarian and zoologist. Proud to speak openly about my autism.',
      identityTag: 'Upper-class white lesbian woman · With citizenship',
      uniqueBonusTitle: 'Systematic Observation',
      uniqueBonusShort: '-1 surcharge during active Crises on any good',
      uniqueBonusDesc: 'Detailed analysis mitigates bottlenecks: reduces by 1 point the extra cost imposed by any active Unexpected Crisis.'
    },
    whina: {
      bio: 'I am a public school teacher and researcher on Indigenous causes.',
      identityTag: 'Middle-class Polynesian heterosexual woman · With citizenship',
      uniqueBonusTitle: 'Ancestral Stewardship',
      uniqueBonusShort: '-1 Environment cost · +1 Legitimacy on Health/Environment',
      uniqueBonusDesc: 'Reduces Environment Goods cost by 1 additional point and adds +1 extra Legitimacy when communalizing Health or Environment Goods.'
    },
    yayo: {
      bio: 'I am a university professor. I write and speak publicly about ecofeminism.',
      identityTag: 'Middle-class white heterosexual woman · With citizenship',
      uniqueBonusTitle: 'Ecofeminist Economy',
      uniqueBonusShort: '-1 Environment cost · +1 Wellness communalizing environment',
      uniqueBonusDesc: 'Reduces Environment Goods cost by 1 additional point and recovers +1 vital Wellness when turning any environmental tile into a Common Good.'
    }
  },
  crises: {
    crisis_urban_bubble: {
      title: 'Urban Speculative Bubble',
      description: 'Real-estate pressure adds +3 Wellness to unlock Urban tiles and cuts their yield by -1.'
    },
    crisis_health_supply: {
      title: 'Medical Supply Shortage',
      description: 'Logistical bottlenecks raise Health recovery costs by +3 Wellness and cut yields by -1.'
    },
    crisis_knowledge_paywall: {
      title: 'Digital Patent Enclosure',
      description: 'New restrictions add +2 Wellness to unlock Knowledge goods and reduce their yield by -1.'
    },
    crisis_water_stress: {
      title: 'Sudden Water Stress',
      description: 'Unexpected local drought adds +3 Wellness to Environmental regeneration cost and cuts yield by -1.'
    },
    crisis_market_inflation: {
      title: 'General Supply Inflation',
      description: 'Cross-sector price pressure: all board resources cost +2 extra Wellness to unlock.'
    },
    crisis_civic_surge: {
      title: 'Neighborhood Emergency Fund',
      description: 'Unexpected neighborhood solidarity: lowers unlock cost by -2 Wellness across all resources and adds +1 yield.'
    }
  },
  weatherEvents: {
    DROUGHT: {
      title: 'Prolonged Drought',
      description: 'Lack of rain dries aquifers and crops: affected tiles cost +2 extra to unlock and yield -1 temporarily.'
    },
    TORRENTIAL_RAIN: {
      title: 'Torrential Rain',
      description: 'Heavy downpours flood access routes and supplies: +2 unlock cost and -1 temporary yield on flooded tiles.'
    },
    HEATWAVE: {
      title: 'Urban Heatwave',
      description: 'Extreme heat strains affected nodes: +2 transformation cost and -1 Wellness/Legitimacy return.'
    },
    FROST_WAVE: {
      title: 'Snow & Frost Wave',
      description: 'Freezing conditions hinder community upkeep: +1 unlock cost and -1 yield on affected tiles.'
    },
    SOLAR_BLOOM: {
      title: 'Regenerative Solstice',
      description: 'Mild weather and abundant sunlight revitalize the district: -2 unlock cost and +1 bonus resource on favored tiles.'
    }
  },
  achievements: {
    first_common: { title: 'First Common Reclaimed', description: 'Transform or communalize your first resource into a Common Good.' },
    successful_rescue: { title: 'Solidarity Rescue Success', description: 'Pay solidarity bail to free a comrade from the Detention Center.' },
    first_public: { title: 'Initial De-Privatization', description: 'Convert a private good into Public Management for the first time.' },
    mutual_protection: { title: 'Neighborhood Shield', description: 'Share a tile with another player to block a speculator attack together.' },
    assembly_voice: { title: 'Voice in the Assembly', description: 'Participate in a Neighborhood Assembly or collective ballot.' },
    commons_architect: { title: 'Architect of the Commons', description: 'Communalize 5 resources across your local matches.' },
    sector_complete: { title: '100% Communalized Sector', description: 'Turn every resource in a single sector into Common Goods.' },
    agora_entry: { title: 'Bound for the Central Agora', description: 'Reach the required Collective Legitimacy and enter the Central Agora.' },
    collective_insurrection: { title: 'Collective Insurrection', description: 'Gather the community in the Central Agora to communalize an entire sector.' },
    radical_victory: { title: 'Radical Happiness', description: 'Achieve Total Community Victory by communalizing every good on the board.' }
  },
  speculators: {
    '1': 'Real-Estate Vulture Fund',
    '2': 'Pharmaceutical Corporation',
    '3': 'Tech Monopoly'
  },
  neighborhoodDecision: {
    title: 'Neighborhood Space Allocation Referendum',
    description: 'Neighbors call an in-situ vote to decide the fate of local lots and venues. Move to active polling tiles (Cooperative [4], P2P Network [14], Social Center [24], Eco Shop [31]) to cast your ballot. Neighborhood trust weights each vote.',
    rewardSummary: '+2 Legitimacy, +2 Wellness, and automatic conversion of 1 good to Common.',
    referendumActor: 'Neighborhood Referendum'
  },
  actors: {
    gameMaster: 'Game Master',
    globalCard: 'Global Card',
    situationCard: 'Situation Card',
    neighborhoodDecision: 'Neighborhood Decision',
    agoraCenter: 'Central Agora',
    agoraAssembly: 'Agora Assembly',
    unexpectedCrisis: 'Unexpected Crisis',
    dynamicWeather: 'Dynamic Weather',
    cooperativeAchievement: 'Cooperative Achievement',
    mutualProtection: 'Mutual Protection',
    community: 'Community'
  },
  logs: {
    roundStart: '--- START OF ROUND {round} OF {maxRounds} ---',
    globalCardApplied: '[{title}] {outcome}',
    situationCardApplied: '[{title}] {outcome}',
    playerMoved: 'Moved {roll} tiles to "{tile}".',
    playerMovedAgoraColumn: 'Climbed {roll} steps up the Agora column to "{tile}".',
    playerReboundAgora: 'Roll overshot the Central Agora: rebounded along the column to "{tile}".',
    playerBlockedRebound: 'Tile occupied by 2 tokens! Rebounded to "{tile}".',
    playerExitedAgora: 'Exited the Central Agora to "{tile}".',
    detentionServed: '{actor} completed detention and leaves the Detention Center!',
    detentionSkipped: 'Remains in the Detention Center ({rounds} round(s) left).',
    visitedInalienable: 'Visits the common space "{tile}" (+2 Wellness, +2 Legitimacy).',
    visitedCommon: 'Enjoys common good "{tile}" (+{wellness} Wellness, +{legitimacy} Legitimacy).',
    visitedPublic: 'Rests on public good "{tile}" receiving +{wellness} Wellness and +{legitimacy} Legitimacy.',
    visitedPrivate: 'Landed on "{tile}" (Private Good).',
    unlockCommon: 'De-privatized! {actor} transformed "{tile}" into a Common Good ({cost} Wellness + {skill} Skill · +{repDelta} Rep).',
    unlockPublic: 'De-privatized! {actor} transformed "{tile}" into a Public Good ({cost} Wellness + {skill} Skill · +{repDelta} Rep).',
    botInsufficientWellness: '[BOT] Not enough Wellness to de-privatize "{tile}".',
    passTurnReward: 'Passes on "{tile}" and collects +{wellness} Wellness and +{legitimacy} Legitimacy.',
    passTurnSimple: 'Passes turn without transforming "{tile}".',
    assemblyLanded: 'Participated in the Neighborhood Assembly (-2 Wellness, +2 Legitimacy, +2 Rep → {repScore}).',
    bankPenalty: 'Landed on the Private Bank! Loses 6 Wellness and -2 Rep ({repScore}).',
    casinoPenalty: 'Landed on the Casino! Loses 6 Legitimacy and -2 Rep ({repScore}).',
    detainedAdmin: 'Detained in the Detention Center for {rounds} round(s).',
    bureaucracyPass: '{actor} passes Bureaucracy without filing paperwork.',
    bureaucracyConverted: 'Public Conversion: {actor} turned "{tile}" into a Public Good for {cost} Wellness (+2 Rep → {repScore}).',
    crowdfundPass: '{actor} passes Crowdfunding keeping their Wellness.',
    crowdfundDonated: 'Mutual Aid: {actor} donated {amount} Wellness to {target} at Crowdfunding (+{legitimacy} Legitimacy, +{repGain} Rep).',
    rescuePaid: 'Community Solidarity! {actor} paid {cost} Wellness and rescued {target} from Detention (+4 Rep → {repScore}).',
    tragedyTriggered: '{actor} triggered Tragedy of the Commons and opened an emergency assembly.',
    tragedyConfirmed: 'Tragedy of the Commons: sacrificed {tiles}.',
    agoraEntered: '{actor} entered the Central Agora for Collective Insurrection!',
    agoraInsufficientLegit: 'Insufficient collective legitimacy ({current}/{required} required).',
    agoraInsurrectionCompleted: 'COLLECTIVE VOTE TRIUMPHANT! Assembly communalized all {category}.',
    neighborhoodReferendumCalled: 'Referendum called: {title}! Visit polling tiles on the board to vote.',
    neighborhoodVoteNeedStation: '{actor} tried to vote but is not on an in-situ polling tile.',
    neighborhoodVoteCast: '{actor} voted in-situ (+2 Wellness, +{legitimacy} Legitimacy, quorum {accumulated}/{required}).',
    neighborhoodQuorumReached: 'Quorum reached ({accumulated}/{required})! The referendum consolidated a new Common Good.',
    crisisStarted: '{title}: {description} ({turns} turns).',
    crisisExpired: '"{title}" subsided. Resource costs and yields return to normal.',
    weatherEventStarted: 'Active weather event: {title} ({turns} turns).',
    weatherEventExpired: '"{title}" cleared. Weather and affected tiles return to normal.',
    speculatorMoved: 'Advanced {roll} tile(s) to "{tile}".',
    speculatorFrozen: 'Frozen at "{tile}" (0 steps).',
    speculatorMutualProtection: 'Mutual Protection! Sharing the tile blocked {speculator}\'s attack.',
    speculatorBoughtTile: 'Speculative buyout! Privatized "{tile}" (Public → Private).',
    speculatorVandalizedTile: 'Speculator vandalism! Downgraded "{tile}" (Common → Public).',
    speculatorDetainedPlayer: 'Captured {target} and locked them in Detention for {rounds} round(s)!',
    speculatorStoleWellness: 'Exploited {target}, draining {amount} Wellness Points.',
    speculatorStoleLegitimacy: 'Discredited {target}, draining {amount} Legitimacy Points.',
    achievementUnlocked: '🏆 Achievement unlocked! "{title}": {description}'
  }
};
