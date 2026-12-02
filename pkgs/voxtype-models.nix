{ fetchurl, linkFarm }:
let
  whisper =
    name: hash:
    fetchurl {
      url = "https://huggingface.co/ggerganov/whisper.cpp/resolve/5359861c739e955e79d9a303bcbc70fb988958b1/ggml-${name}.bin";
      inherit hash;
    };
  parakeetFile =
    name: hash:
    fetchurl {
      url = "https://huggingface.co/istupakov/parakeet-tdt-0.6b-v3-onnx/resolve/8f23f0c03c8761650bdb5b40aaf3e40d2c15f1ce/${name}";
      inherit hash;
    };
in
{
  "small.en" = whisper "small.en" "sha256-xhONbVjsyDIgl+D5h8MvG+i7ChhTKj+I9zTRu/nEHl0=";
  "medium.en" = whisper "medium.en" "sha256-zDfpNHgzjsdwAoGnrDChASiSnrj0J92i6GX6qPbaQ1Y=";
  "large-v3-turbo" = whisper "large-v3-turbo" "sha256-H8cPd0046xaZk6w5Huo1fvR8iHV+9y7llDh5t+jivGk=";
  # The file set voxtype's own download fetches; the encoder finds its .data sibling by relative path.
  "parakeet-tdt-0.6b-v3" = linkFarm "parakeet-tdt-0.6b-v3" {
    "encoder-model.onnx" =
      parakeetFile "encoder-model.onnx" "sha256-mKdLIbTMABfB5wMDGaSpb0qVBuUPBwjzpRbQKnfJa7E=";
    "encoder-model.onnx.data" =
      parakeetFile "encoder-model.onnx.data" "sha256-miLTcsUUVcNPE0BdolILrvtxJb0WmBOXVhQj7TLSTzY=";
    "decoder_joint-model.onnx" =
      parakeetFile "decoder_joint-model.onnx" "sha256-6Xjd9miFJxgsEP3i60uDBoQhZImF7yP3qGvnMr6HBsE=";
    "vocab.txt" = parakeetFile "vocab.txt" "sha256-1YVEZ56kvGrFY9H1Ret9R0vWz6Rn8KbiwdwcfTfjw10=";
    "config.json" = parakeetFile "config.json" "sha256-ZmkDx2uXmMrywhCv1PbNYLCKjb+YAOyNejvA0hSKxGY=";
  };
}
