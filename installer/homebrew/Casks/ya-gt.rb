# YA-GT per Homebrew (Mac). Va nel repository ic8tem/homebrew-tap, in Casks/ya-gt.rb.
# Installazione: brew install --cask ic8tem/tap/ya-gt
# La cask scarica sempre l'ultima Release (YA-GT avvisa da solo quando ne esce una nuova: brew upgrade --cask --greedy ya-gt).
cask "ya-gt" do
  arch arm: "apple-silicon", intel: "intel"

  version :latest
  sha256 :no_check

  url "https://github.com/ic8tem/ya-gt/releases/latest/download/YA-GT-mac-#{arch}-app.zip"
  name "YA-GT"
  desc "Spot map of a callsign (PSKReporter, RBN, DX cluster) with VOACAP propagation"
  homepage "https://github.com/ic8tem/ya-gt"

  depends_on macos: ">= :sonoma"

  # in ~/YA-GT: YA-GT.ini e la cartella Dati nascono accanto a YA-GT.app
  app "YA-GT.app", target: "#{Dir.home}/YA-GT/YA-GT.app"

  postflight do
    system_command "/usr/bin/xattr", args: ["-dr", "com.apple.quarantine", "#{Dir.home}/YA-GT/YA-GT.app"]
  end

  caveats <<~EOS
    YA-GT is in ~/YA-GT (YA-GT.ini and the Dati folder next to YA-GT.app).
    YA-GT si trova in ~/YA-GT (YA-GT.ini e la cartella Dati accanto a YA-GT.app).
  EOS
end
