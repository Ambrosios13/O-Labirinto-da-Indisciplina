using System.Collections.Generic;

namespace Labirinto;

/// <summary>O tom de uma fala; muda a cor da caixa.</summary>
public enum Mood { Friendly, Wicked, Mystic, Song, Alert }

/// <summary>Um assunto do goblin: falas soltas que ele sorteia sem repetir até esgotar.</summary>
public sealed record GoblinTopic(string Name, Mood Mood, string[] Lines);

/// <summary>Tudo o que o goblin diz por conta própria. Edite à vontade: há teste para quantidade e tamanho.</summary>
public static class GoblinLines
{
    public static readonly GoblinTopic Wicked = new("malignas", Mood.Wicked, new[]
    {
        "Se você cair, eu fico com as suas botas. Brincadeira. Quase.",
        "O último que passou por aqui me chamava de amigo. O último.",
        "Eu conheço um atalho. Ele termina dentro de uma boca.",
        "Adoro o som que a esperança faz quando bate numa parede sem saída.",
        "Vai com calma. Os ossos do corredor também tinham pressa.",
        "O labirinto sente fome às terças. Que dia é hoje mesmo?",
        "Se ouvir seu nome vindo de um beco, não responda. Pode ser eu.",
        "Eu não empurro ninguém em buracos. Há anos.",
        "Seu medo tem um cheiro ótimo. Parece pão quente.",
        "Quantas vezes você já desistiu hoje? O labirinto está contando.",
        "Pode descansar. Eu vigio. Eu e aquela coisa atrás de você.",
        "Não se preocupe, ninguém morre aqui de tédio.",
        "Já enterrei muitas promessas nestes corredores. As suas cabem ali no canto.",
        "Amanhã você tenta, não é? Eles todos disseram isso.",
        "Eu torço por você. Também torço pelos monstros. Sou muito torcedor.",
        "Guardei um dente de cada visitante. Sorria, deixa eu ver o seu.",
        "A saída existe. Só não prometi que é para este lado.",
        "Quando a tocha treme, é alguém rindo. Hoje ela não parou.",
    });

    public static readonly GoblinTopic Mystic = new("místicas", Mood.Mystic, new[]
    {
        "As pedras lembram quem pisou nelas. Pise com intenção.",
        "O labirinto não foi construído. Foi adiado até virar parede.",
        "Cada guardião nasceu de algo que alguém deixou para depois.",
        "Quando um deles cai, o mundo respira e muda de lugar.",
        "A gruta não se move porque é a única coisa sincera aqui.",
        "Há uma lua debaixo deste chão. Nunca a vi cheia.",
        "Os cristais verdes cantam baixo. Encoste o ouvido, mas não a língua.",
        "O monólito é um relógio. Ele marca o que você não fez.",
        "Dizem que a primeira parede foi um simples 'só mais cinco minutos'.",
        "Se sonhar com um corredor, não escolha a esquerda.",
        "O discernimento não corta carne. Corta desculpas.",
        "Há quem diga que o labirinto tem o formato de uma cabeça.",
        "As tochas queimam sem ninguém acender. Prefiro não perguntar quem.",
        "Sete portas, sete sombras. Nenhuma delas é estranha a você.",
        "O que se repete com cuidado vira chave. O que se repete sem pensar vira cela.",
        "Escute: o silêncio daqui tem três camadas. A última pronuncia nomes.",
        "A cor da pedra é o humor do guardião vazando pelas frestas.",
        "Você não chegou aqui. Você foi ficando.",
    });

    public static readonly GoblinTopic Casual = new("descontraídas", Mood.Friendly, new[]
    {
        "Você prefere cogumelo cozido ou cogumelo muito cozido?",
        "Eu tinha um mapa. Estava com fome. Agora não tenho mapa.",
        "Minha orelha esquerda coça. Isso é chuva ou rastejante.",
        "Já te contei que fui campeão de esconde-esconde? Ninguém me achou até hoje.",
        "Este capuz é novo. Quer dizer, é novo para mim.",
        "Se achar uma meia listrada por aí, é minha.",
        "Contei as pedras deste labirinto. Parei em onze. É o quanto sei contar.",
        "Pé esquerdo, pé direito. Andar é fácil quando a gente não pensa.",
        "Você caminha bonito. Meio torto, mas bonito.",
        "Eu faria sopa agora. Falta a panela, a água e a sopa.",
        "A lanterna se chama Dulce. Não ria. Ela se ofende.",
        "Sabe o que seria ótimo? Uma cadeira. Uma só.",
        "Uma vez briguei com minha própria sombra. Deu empate.",
        "Se eu sumir, procure perto do cheiro de comida.",
        "Gosto de você. Você escuta e quase nunca reclama.",
        "Minhas pernas são curtas, mas a minha opinião é enorme.",
        "Aquele cogumelo ali me olhou torto.",
        "Não sou baixo. O teto é que é exibido.",
        "Quando a gente sair daqui, você me paga um bolo.",
        "Parceria é isso: você apanha e eu comento.",
    });

    public static readonly GoblinTopic Memories = new("lembranças", Mood.Mystic, new[]
    {
        "Minha avó dizia: goblin que conta passos nunca conta histórias.",
        "Já houve um jardim aqui. Ficava ontem à direita.",
        "Conheci o Carcereiro quando as grades dele ainda estavam abertas.",
        "Acompanhei muita gente. Lembro do rosto de quem voltou para casa.",
        "Um viajante me ensinou a assobiar. Depois o corredor o levou, assobiando.",
        "Eu já tive outro nome. O labirinto ficou com ele.",
        "Antigamente as paredes eram baixas. A gente via o horizonte.",
        "Houve uma festa na gruta. Dançamos até o monólito pedir silêncio.",
        "Uma menina desenhou um mapa perfeito. No dia seguinte o desenho mudou.",
        "Meu tio virou estátua tentando decidir um caminho.",
        "Guardei uma folha seca lá de fora. Às vezes eu cheiro e finjo.",
        "Não lembro como é o sol. Você me conta depois?",
    });

    public static readonly GoblinTopic Discipline = new("conselhos", Mood.Friendly, new[]
    {
        "Um golpe bem dado vale mais que três apressados.",
        "Respire antes de atacar. O fôlego é a sua verdadeira arma.",
        "Não precisa vencer o labirinto hoje. Precisa vencer o próximo corredor.",
        "Quem esquiva cedo demais paga duas vezes.",
        "Errou o caminho? Ótimo. Agora você sabe um que não é.",
        "Coragem é fácil. Voltar depois de cair é que dá trabalho.",
        "Escolha uma parede e siga. Hesitar também cansa.",
        "A pressa abre a guarda. Eu já vi.",
        "Olhe os ombros do inimigo. Eles avisam antes das garras.",
        "Bloquear na hora certa devolve o golpe. Treine o ouvido.",
        "Pequenos passos, repetidos, atravessam qualquer coisa.",
        "Se o fôlego acabar, pare de bater e comece a andar.",
        "Você já está mais longe do que quando acordou.",
        "Fazer mal feito ainda ganha de não fazer.",
        "O monstro de amanhã é o rastejante que você ignora hoje.",
        "Descansar não é desistir. Desistir é que se disfarça de descanso.",
    });

    public static readonly GoblinTopic Riddles = new("enigmas", Mood.Mystic, new[]
    {
        "O que cresce quanto mais você tira dele? Um buraco. Ou uma dívida.",
        "Quanto mais se anda nele, mais longe fica o começo. O que é? Isto aqui.",
        "Tenho dentes e não mordo, abro portas que não são minhas. Pensa aí.",
        "O que você promete todo dia e nunca encontra? O amanhã.",
        "Fala sem boca e responde só o que ouve. Eco... eco... eco.",
        "O que se quebra só de dizer o nome? O silêncio. Pronto, quebrei.",
        "Duas portas: uma mente, outra também. Para qual você vai?",
        "Quem é pesado quando adiado e leve quando feito? Tudo.",
    });

    public static readonly GoblinTopic Cave = new("gruta", Mood.Friendly, new[]
    {
        "Gruta, doce gruta. Aqui nada nos alcança.",
        "Sempre voltamos para cá. É o único endereço que não muda.",
        "Quatro portas. Escolha uma com a barriga, a cabeça demora.",
        "Aqueça as mãos numa tocha antes de sair.",
        "O monólito parece mais alto quando você está com dúvida.",
        "Daqui o labirinto parece quieto. É fingimento.",
    });

    public static readonly GoblinTopic Corridor = new("corredor", Mood.Friendly, new[]
    {
        "Já passamos por aquele cogumelo. Ou era um primo dele.",
        "Beco sem saída é só um corredor com opinião.",
        "Se a pedra mudou de cor, alguém grande está por perto.",
        "Siga o cheiro de musgo molhado. Não leva a lugar nenhum, mas é gostoso.",
        "Aquela cara de pedra serve de referência. E de susto.",
        "Esquerda, esquerda, esquerda... a gente está desenhando um quadrado.",
        "Estes ossos não estavam aqui ontem.",
        "Fale baixo. As raízes fofocam.",
    });

    public static readonly GoblinTopic Idle = new("parado", Mood.Friendly, new[]
    {
        "Estamos parados por estratégia ou por preguiça?",
        "Posso esperar. Sou imortal. Você, nem tanto.",
        "Se for cochilar, eu desenho um bigode em você.",
        "Pensando na vida? Ela está lá fora, depois dos guardiões.",
        "Tá bom, eu danço enquanto você decide.",
        "O musgo já está crescendo no seu pé.",
        "Quando quiser. Sem pressa. Com um pouquinho de pressa.",
        "Olha, descobri que consigo ficar num pé só. Quase.",
    });

    public static readonly GoblinTopic Running = new("correndo", Mood.Friendly, new[]
    {
        "Ei! Minhas pernas são metade das suas!",
        "Correr é ótimo. Para onde mesmo?",
        "Se estamos fugindo, avise. Eu grito junto.",
        "Devagar nas curvas! A Dulce balança.",
        "Isso! Vento na orelha!",
        "Quem chegar por último vira estalactite.",
    });

    public static readonly GoblinTopic Victory = new("vitória", Mood.Friendly, new[]
    {
        "Menos um! Esse não vai fazer falta.",
        "Bela pancada. Eu teria feito igual, se lutasse.",
        "Ele pediu. Eu ouvi.",
        "Você está pegando o jeito.",
        "Anotado: não brigar com você.",
        "Rápido e limpo. Mais rápido que limpo.",
    });

    public static readonly GoblinTopic Hurt = new("dano", Mood.Alert, new[]
    {
        "Ai! Doeu até em mim.",
        "Levanta essa guarda!",
        "Eles avisam antes de bater. Olhe!",
        "Respira. Não troque golpe por golpe.",
        "Esquiva! É de graça! Quer dizer, custa fôlego.",
        "Essa vai deixar marca.",
    });

    public static readonly GoblinTopic Arena = new("arena", Mood.Alert, new[]
    {
        "Olha o tamanho deste salão. Ninguém faz sala grande à toa.",
        "Os pilares são seus amigos. Os únicos aqui, tirando eu.",
        "Daqui para frente eu torço em voz baixa.",
        "Entre quando seu fôlego estiver cheio.",
    });

    /// <summary>Velhas canções do labirinto, cantadas verso a verso.</summary>
    public static readonly string[][] Songs =
    {
        new[]
        {
            "Dorme a pedra, acorda o passo,",
            "quem adia perde o laço,",
            "gira o muro, muda o chão,",
            "só não gira o coração.",
        },
        new[]
        {
            "Sete sombras na panela,",
            "uma chave, uma janela,",
            "quem mexer com paciência",
            "tira o gosto da sentença.",
        },
        new[]
        {
            "Lá vai Dulce, a lanterninha,",
            "alumiando a vida minha,",
            "se apagar, não tem problema:",
            "no escuro eu canto o mesmo tema.",
        },
        new[]
        {
            "O guardião bateu na grade,",
            "quis gritar sua vontade,",
            "tanta raiva ele guardou",
            "que a si mesmo encarcerou.",
        },
        new[]
        {
            "Amanhã, disse o viajante,",
            "amanhã sigo adiante,",
            "amanhã, e o musgo veio,",
            "e o cobriu de pé, no meio.",
        },
    };

    public static readonly IReadOnlyList<GoblinTopic> Topics = new[]
    {
        Wicked, Mystic, Casual, Memories, Discipline, Riddles, Cave, Corridor, Idle, Running, Victory, Hurt, Arena,
    };
}
